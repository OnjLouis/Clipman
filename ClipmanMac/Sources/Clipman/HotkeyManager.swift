import AppKit
import Carbon

@MainActor
final class HotkeyManager: NSObject {
    enum Action {
        case showHistory
        case toggleMonitoring
        case saveCurrentClipboard
        case quickClip
        case quickCopy(entryID: String)
        case secret(entryID: String)
    }

    typealias RegisterHotkey = (HotkeyDescriptor, EventHotKeyID) -> (() -> Void)?

    var handler: ((Action) -> Void)?
    var captureChanged: ((Bool) -> Void)?
    private let registerHotkey: RegisterHotkey
    private var releaseHotkeys: [() -> Void] = []
    private var actionsByID: [UInt32: Action] = [:]
    private var registrationSignature: OSType = 0x434C504D
    private var registerConfiguredHotkeys: (() -> Void)?
    private var captureField: HotkeyCaptureField?
    private var remoteCapture = false
    nonisolated(unsafe) private static weak var current: HotkeyManager?

    init(registerHotkey: RegisterHotkey? = nil) {
        self.registerHotkey = registerHotkey ?? Self.registerWithCarbon
        super.init()
        Self.current = self
        let notifications = NotificationCenter.default
        notifications.addObserver(self, selector: #selector(windowBecameKey(_:)), name: NSWindow.didBecomeKeyNotification, object: nil)
        notifications.addObserver(self, selector: #selector(windowStoppedCapturing(_:)), name: NSWindow.didResignKeyNotification, object: nil)
        notifications.addObserver(self, selector: #selector(windowStoppedCapturing(_:)), name: NSWindow.willCloseNotification, object: nil)
        notifications.addObserver(self, selector: #selector(applicationBecameActive(_:)), name: NSApplication.didBecomeActiveNotification, object: nil)
        notifications.addObserver(self, selector: #selector(applicationResignedActive(_:)), name: NSApplication.didResignActiveNotification, object: nil)
        var eventType = EventTypeSpec(eventClass: OSType(kEventClassKeyboard), eventKind: UInt32(kEventHotKeyPressed))
        InstallEventHandler(GetApplicationEventTarget(), { _, event, _ in
            var hotkeyID = EventHotKeyID()
            GetEventParameter(event, EventParamName(kEventParamDirectObject), EventParamType(typeEventHotKeyID), nil, MemoryLayout<EventHotKeyID>.size, nil, &hotkeyID)
            HotkeyManager.scheduleAction {
                guard let manager = HotkeyManager.current,
                      hotkeyID.signature == manager.registrationSignature,
                      let action = manager.actionsByID[hotkeyID.id]
                else {
                    return
                }
                manager.handler?(action)
            }
            return noErr
        }, 1, &eventType, nil, nil)
    }

    nonisolated static func scheduleAction(_ action: @escaping @MainActor @Sendable () -> Void) {
        // The main dispatch queue cannot reenter a handler running a modal editor.
        // Its run loop can, so subsequent hotkeys can hide or restore that editor.
        RunLoop.main.perform(inModes: [.common, .modalPanel, .eventTracking]) {
            MainActor.assumeIsolated { action() }
        }
        CFRunLoopWakeUp(CFRunLoopGetMain())
    }

    func register(showHistory: HotkeyDescriptor, toggleMonitoring: HotkeyDescriptor, saveCurrentClipboard: HotkeyDescriptor?, quickClip: HotkeyDescriptor?, quickCopies: [String: HotkeyDescriptor], secrets: [String: HotkeyDescriptor] = [:]) {
        registerConfiguredHotkeys = { [weak self] in
            self?.registerBindings(showHistory: showHistory, toggleMonitoring: toggleMonitoring,
                                   saveCurrentClipboard: saveCurrentClipboard, quickClip: quickClip,
                                   quickCopies: quickCopies, secrets: secrets)
        }
        if captureField == nil && !remoteCapture { registerConfiguredHotkeys?() }
    }

    func setRemoteCapture(_ active: Bool) {
        guard active != remoteCapture else { return }
        remoteCapture = active
        updateCaptureRegistration()
    }

    static func captureFocusChanged(_ field: HotkeyCaptureField, focused: Bool) {
        guard let manager = current else { return }
        if focused, field.window?.isKeyWindow == true {
            manager.setCaptureField(field)
        } else if !focused, manager.captureField === field {
            manager.setCaptureField(nil)
        }
    }

    @objc private func windowBecameKey(_ notification: Notification) {
        guard let window = notification.object as? NSWindow else { return }
        setCaptureField(window.firstResponder as? HotkeyCaptureField)
    }

    @objc private func windowStoppedCapturing(_ notification: Notification) {
        guard let window = notification.object as? NSWindow, captureField?.window === window else { return }
        setCaptureField(nil)
    }

    @objc private func applicationBecameActive(_: Notification) {
        setCaptureField(NSApp.keyWindow?.firstResponder as? HotkeyCaptureField)
    }

    @objc private func applicationResignedActive(_: Notification) {
        setCaptureField(nil)
    }

    private func setCaptureField(_ field: HotkeyCaptureField?) {
        let wasCapturing = captureField != nil
        captureField = field
        if wasCapturing == (field != nil) { return }
        captureChanged?(field != nil)
        updateCaptureRegistration()
    }

    private func updateCaptureRegistration() {
        if captureField == nil && !remoteCapture {
            registerConfiguredHotkeys?()
        } else {
            // Carbon must release the key for AppKit to deliver it to the capture field.
            clearRegistrations()
        }
    }

    private func registerBindings(showHistory: HotkeyDescriptor, toggleMonitoring: HotkeyDescriptor,
                                  saveCurrentClipboard: HotkeyDescriptor?, quickClip: HotkeyDescriptor?,
                                  quickCopies: [String: HotkeyDescriptor], secrets: [String: HotkeyDescriptor]) {
        clearRegistrations()
        var reserved = Set(quickCopies.values).union(Set(secrets.values))
        if let saveCurrentClipboard { reserved.insert(saveCurrentClipboard) }
        if let quickClip { reserved.insert(quickClip) }
        register(showHistory, action: .showHistory, id: 1)
        for alias in showHistory.layoutFallbacks {
            if alias != showHistory && alias != toggleMonitoring && !reserved.contains(alias) {
                register(alias, action: .showHistory, id: nextAvailableID(startingAt: 10))
            }
        }
        register(toggleMonitoring, action: .toggleMonitoring, id: 2)
        for alias in toggleMonitoring.layoutFallbacks {
            if alias != showHistory && alias != toggleMonitoring && !reserved.contains(alias) {
                register(alias, action: .toggleMonitoring, id: nextAvailableID(startingAt: 20))
            }
        }
        var nextQuickCopyID: UInt32 = 1000
        for (entryID, descriptor) in quickCopies.sorted(by: { $0.key < $1.key }) where descriptor.isValid {
            while actionsByID[nextQuickCopyID] != nil {
                nextQuickCopyID += 1
            }
            register(descriptor, action: .quickCopy(entryID: entryID), id: nextQuickCopyID)
            nextQuickCopyID += 1
        }
        if let saveCurrentClipboard, saveCurrentClipboard.isValid {
            register(saveCurrentClipboard, action: .saveCurrentClipboard, id: 3)
        }
        if let quickClip, quickClip.isValid {
            register(quickClip, action: .quickClip, id: 4)
        }
        var nextSecretID: UInt32 = 3000
        var usedHotkeys = Set(quickCopies.values)
        usedHotkeys.insert(showHistory)
        usedHotkeys.insert(toggleMonitoring)
        if let saveCurrentClipboard { usedHotkeys.insert(saveCurrentClipboard) }
        if let quickClip { usedHotkeys.insert(quickClip) }
        for (entryID, descriptor) in secrets.sorted(by: { $0.key < $1.key }) where descriptor.isValid {
            guard !usedHotkeys.contains(descriptor) else { continue }
            usedHotkeys.insert(descriptor)
            while actionsByID[nextSecretID] != nil {
                nextSecretID += 1
            }
            register(descriptor, action: .secret(entryID: entryID), id: nextSecretID)
            nextSecretID += 1
        }
    }

    func unregisterAll() {
        registerConfiguredHotkeys = nil
        captureField = nil
        clearRegistrations()
    }

    private func clearRegistrations() {
        // Ignore a queued Carbon event from a previous set of shortcut assignments.
        registrationSignature &+= 1
        for release in releaseHotkeys { release() }
        releaseHotkeys.removeAll()
        actionsByID.removeAll()
    }

    private func register(_ descriptor: HotkeyDescriptor, action: Action, id: UInt32) {
        guard descriptor.isValid else { return }
        let hotkeyID = EventHotKeyID(signature: registrationSignature, id: id)
        guard let release = registerHotkey(descriptor, hotkeyID) else { return }
        releaseHotkeys.append(release)
        actionsByID[id] = action
    }

    private static func registerWithCarbon(_ descriptor: HotkeyDescriptor, _ hotkeyID: EventHotKeyID) -> (() -> Void)? {
        var ref: EventHotKeyRef?
        let status = RegisterEventHotKey(descriptor.keyCode, descriptor.modifiers.carbonFlags, hotkeyID, GetApplicationEventTarget(), 0, &ref)
        guard status == noErr, let ref else { return nil }
        return { _ = UnregisterEventHotKey(ref) }
    }

    private func nextAvailableID(startingAt value: UInt32) -> UInt32 {
        var id = value
        while actionsByID[id] != nil {
            id += 1
        }
        return id
    }
}

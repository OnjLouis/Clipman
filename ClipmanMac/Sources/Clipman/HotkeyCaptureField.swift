import AppKit
import Carbon

@MainActor
protocol HotkeyCaptureFieldDelegate: AnyObject {
    func hotkeyCaptureFieldDidChange(_ field: HotkeyCaptureField)
}

final class HotkeyCaptureField: NSTextField {
    weak var hotkeyDelegate: HotkeyCaptureFieldDelegate?
    private var trackedModifiers: HotkeyDescriptor.Modifiers = []
    var descriptor: HotkeyDescriptor? {
        didSet {
            stringValue = descriptor?.description ?? ""
        }
    }

    override var acceptsFirstResponder: Bool { true }
    override var needsPanelToBecomeKey: Bool { true }

    override init(frame frameRect: NSRect) {
        super.init(frame: frameRect)
        configureCaptureField()
    }

    required init?(coder: NSCoder) {
        super.init(coder: coder)
        configureCaptureField()
    }

    private func configureCaptureField() {
        isEditable = false
        isSelectable = false
        focusRingType = .default
        setAccessibilityRole(.textField)
        setContextHelp("Press a valid global shortcut. Clipman's shortcuts pause while this field has focus. Two modifiers are safest. One modifier is allowed only with function keys, Grave, Backslash, or ISO section. Press Delete or Backspace to clear this hotkey. Plain F1 opens help without changing the shortcut.")
    }

    override func becomeFirstResponder() -> Bool {
        let becameFirstResponder = super.becomeFirstResponder()
        if becameFirstResponder {
            trackedModifiers = []
            HotkeyManager.captureFocusChanged(self, focused: true)
        }
        return becameFirstResponder
    }

    override func resignFirstResponder() -> Bool {
        let resigned = super.resignFirstResponder()
        if resigned { HotkeyManager.captureFocusChanged(self, focused: false) }
        return resigned
    }

    override func textShouldBeginEditing(_ textObject: NSText) -> Bool {
        false
    }

    override func mouseDown(with event: NSEvent) {
        window?.makeFirstResponder(self)
    }

    override func accessibilityPerformPress() -> Bool {
        window?.makeFirstResponder(self)
        return true
    }

    override func flagsChanged(with event: NSEvent) {
        trackedModifiers = HotkeyDescriptor.Modifiers(eventModifierFlags: event.modifierFlags)
    }

    override func keyDown(with event: NSEvent) {
        if event.keyCode == UInt16(kVK_F1), event.modifierFlags.intersection([.command, .control, .option, .shift]).isEmpty {
            ContextHelp.shared.show()
            return
        }
        if moveFocusIfNeeded(for: event) {
            return
        }
        if clearHotkeyIfNeeded(for: event) {
            return
        }

        let eventModifiers = HotkeyDescriptor.Modifiers(eventModifierFlags: event.modifierFlags)
        let modifiers = eventModifiers.union(trackedModifiers)
        let keyCode = UInt32(event.keyCode)
        let candidate = HotkeyDescriptor(keyCode: keyCode, modifiers: modifiers)
        guard candidate.isValid else {
            NSSound.beep()
            return
        }
        descriptor = candidate
        hotkeyDelegate?.hotkeyCaptureFieldDidChange(self)
    }

    override func performKeyEquivalent(with event: NSEvent) -> Bool {
        if event.keyCode == UInt16(kVK_F1), event.modifierFlags.intersection([.command, .control, .option, .shift]).isEmpty { return false }
        guard window?.firstResponder === self else {
            return false
        }
        if moveFocusIfNeeded(for: event) {
            return true
        }
        if clearHotkeyIfNeeded(for: event) {
            return true
        }
        if event.modifierFlags.contains(.command),
           event.charactersIgnoringModifiers?.lowercased() == "w" {
            return false
        }
        let eventModifiers = HotkeyDescriptor.Modifiers(eventModifierFlags: event.modifierFlags)
        let modifiers = eventModifiers.union(trackedModifiers)
        let candidate = HotkeyDescriptor(keyCode: UInt32(event.keyCode), modifiers: modifiers)
        guard candidate.isValid else {
            if event.modifierFlags.contains(.command) {
                return false
            }
            NSSound.beep()
            return true
        }
        descriptor = candidate
        hotkeyDelegate?.hotkeyCaptureFieldDidChange(self)
        return true
    }

    private func clearHotkeyIfNeeded(for event: NSEvent) -> Bool {
        guard event.keyCode == UInt16(kVK_Delete) || event.keyCode == UInt16(kVK_ForwardDelete) else {
            return false
        }
        descriptor = nil
        trackedModifiers = []
        hotkeyDelegate?.hotkeyCaptureFieldDidChange(self)
        return true
    }

    private func moveFocusIfNeeded(for event: NSEvent) -> Bool {
        guard event.keyCode == UInt16(kVK_Tab) else { return false }
        if event.modifierFlags.contains(.shift) {
            window?.selectPreviousKeyView(self)
        } else {
            window?.selectNextKeyView(self)
        }
        return true
    }
}

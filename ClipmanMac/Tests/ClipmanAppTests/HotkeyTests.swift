import AppKit
import Carbon
import XCTest
@testable import Clipman

final class HotkeyTests: XCTestCase {
    func testBackslashAndGraveShortcutsSurviveReload() throws {
        try assertShortcutsSurviveReload(historyKeyCode: kVK_ANSI_Backslash, monitoringKeyCode: kVK_ANSI_Grave)
    }

    func testSwappedGraveAndISOSectionShortcutsSurviveReload() throws {
        try assertShortcutsSurviveReload(historyKeyCode: kVK_ISO_Section, monitoringKeyCode: kVK_ANSI_Grave)
    }

    private func assertShortcutsSurviveReload(historyKeyCode: Int, monitoringKeyCode: Int) throws {
        let root = FileManager.default.temporaryDirectory.appendingPathComponent("ClipmanHotkeyTests-\(UUID())")
        defer { try? FileManager.default.removeItem(at: root) }
        let store = SettingsStore(applicationSupportURL: root)
        var settings = try store.load()
        settings.showHistoryHotkey = HotkeyDescriptor(keyCode: UInt32(historyKeyCode), modifiers: [.option, .shift])
        settings.toggleMonitoringHotkey = HotkeyDescriptor(keyCode: UInt32(monitoringKeyCode), modifiers: [.option, .shift])
        try store.save(settings)

        let reloaded = try SettingsStore(applicationSupportURL: root).load()
        XCTAssertEqual(reloaded.showHistoryHotkey, settings.showHistoryHotkey)
        XCTAssertEqual(reloaded.toggleMonitoringHotkey, settings.toggleMonitoringHotkey)
    }

    @MainActor func testGlobalShortcutsAreReleasedDuringCaptureAndRestoredOnBlur() throws {
        _ = NSApplication.shared
        var bindings: [HotkeyDescriptor: UInt32] = [:]
        let manager = HotkeyManager { descriptor, hotkeyID in
            XCTAssertNil(bindings.updateValue(hotkeyID.id, forKey: descriptor))
            return { bindings.removeValue(forKey: descriptor) }
        }
        defer { manager.unregisterAll() }
        let modifiers: HotkeyDescriptor.Modifiers = [.option, .shift]
        let history = HotkeyDescriptor(keyCode: UInt32(kVK_ANSI_Grave), modifiers: modifiers)
        let monitor = HotkeyDescriptor(keyCode: UInt32(kVK_ANSI_Backslash), modifiers: modifiers)
        let monitorAlias = HotkeyDescriptor(keyCode: UInt32(kVK_ISO_Section), modifiers: modifiers)
        let window = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 320, height: 120),
                              styleMask: [.titled], backing: .buffered, defer: false)
        let field = HotkeyCaptureField()
        window.contentView?.addSubview(field)
        manager.register(showHistory: history, toggleMonitoring: monitor, saveCurrentClipboard: nil,
                         quickClip: nil, quickCopies: [:])
        let originalBindings = bindings
        XCTAssertEqual(Set(bindings.keys), [history, monitor, monitorAlias])
        XCTAssertTrue(window.makeFirstResponder(field))
        NotificationCenter.default.post(name: NSWindow.didBecomeKeyNotification, object: window)
        XCTAssertTrue(bindings.isEmpty)
        let oldHistoryKey = try XCTUnwrap(NSEvent.keyEvent(with: .keyDown, location: .zero,
            modifierFlags: [.option, .shift], timestamp: 0, windowNumber: window.windowNumber,
            context: nil, characters: "`", charactersIgnoringModifiers: "`", isARepeat: false,
            keyCode: UInt16(kVK_ANSI_Grave)))
        field.keyDown(with: oldHistoryKey)
        XCTAssertEqual(field.descriptor, history)
        NotificationCenter.default.post(name: NSWindow.didResignKeyNotification, object: window)
        XCTAssertEqual(bindings, originalBindings)
        NotificationCenter.default.post(name: NSWindow.didBecomeKeyNotification, object: window)
        XCTAssertTrue(bindings.isEmpty)
        manager.register(showHistory: monitor, toggleMonitoring: history, saveCurrentClipboard: nil,
                         quickClip: nil, quickCopies: [:])
        XCTAssertTrue(bindings.isEmpty)
        XCTAssertTrue(window.makeFirstResponder(nil))
        XCTAssertEqual(bindings[history], originalBindings[monitor])
        XCTAssertEqual(bindings[monitor], originalBindings[history])
        XCTAssertTrue(bindings.keys.contains(monitorAlias))
    }
}

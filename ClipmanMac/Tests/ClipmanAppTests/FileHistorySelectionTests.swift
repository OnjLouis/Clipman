import AppKit
import Carbon
import XCTest
import ClipmanCore
@testable import Clipman

final class FileHistorySelectionTests: XCTestCase {
    @MainActor func testArrowNavigationRetainsSectionFocusAfterSettingsReply() throws {
        _ = NSApplication.shared
        let controller = HistoryWindowController()
        let window = try XCTUnwrap(controller.window)
        let content = try XCTUnwrap(window.contentView)
        func button(in view: NSView, tab: String) -> NSButton? {
            if let button = view as? NSButton, button.identifier?.rawValue == tab { return button }
            return view.subviews.lazy.compactMap { button(in: $0, tab: tab) }.first
        }
        func configure(_ tab: String) {
            controller.configureSort(
                textSortMode: "Manual", textDescending: false, fileSortMode: "Manual", fileDescending: false,
                selectedTab: 0, selectedHistoryTab: tab, historyTabOrder: HistoryTabID.defaultOrder,
                linksHistoryEnabled: false, richTextHistoryEnabled: false, groupFilter: "All"
            )
        }
        configure(HistoryTabID.text)
        let text = try XCTUnwrap(button(in: content, tab: HistoryTabID.text))
        let files = try XCTUnwrap(button(in: content, tab: HistoryTabID.files))
        XCTAssertTrue(window.makeFirstResponder(text))
        for (key, target) in [(kVK_RightArrow, files), (kVK_LeftArrow, text)] {
            let event = try XCTUnwrap(NSEvent.keyEvent(
                with: .keyDown, location: .zero, modifierFlags: [], timestamp: 0, windowNumber: window.windowNumber,
                context: nil, characters: "", charactersIgnoringModifiers: "", isARepeat: false, keyCode: UInt16(key)
            ))
            window.firstResponder?.keyDown(with: event)
            XCTAssertTrue(window.firstResponder === target)
            XCTAssertEqual(target.state, .on)
            configure(target === files ? HistoryTabID.text : HistoryTabID.files)
            XCTAssertTrue(window.firstResponder === target)
            XCTAssertEqual(target.state, .on)
            configure(try XCTUnwrap(target.identifier?.rawValue))
            XCTAssertTrue(window.firstResponder === target)
        }
    }

    @MainActor func testClearingFileRowsPreservesPinnedSelectionAndHandlesEmptyHistory() throws {
        _ = NSApplication.shared
        let controller = HistoryWindowController()
        let pinned = FileClipboardEvent(Files: ["/pinned"], Pinned: true)
        let normal = FileClipboardEvent(Files: ["/normal"])
        controller.update(fileEvents: [pinned, normal])
        controller.showHistoryTab(HistoryTabID.files)
        let table = try historyTable(for: controller)
        table.selectRowIndexes(IndexSet(integer: table.numberOfRows - 1), byExtendingSelection: false)
        controller.update(fileEvents: [pinned])
        XCTAssertEqual(table.numberOfRows, 1)
        XCTAssertEqual(table.selectedRow, 0)
        controller.update(fileEvents: [])
        XCTAssertEqual(table.numberOfRows, 0)
        XCTAssertEqual(table.selectedRow, -1)
        controller.showHistoryTab(HistoryTabID.text)
        controller.showHistoryTab(HistoryTabID.files)
        XCTAssertEqual(table.numberOfRows, 0)
        XCTAssertNil(controller.tableView(table, viewFor: nil, row: 0))
        XCTAssertGreaterThan(controller.tableView(table, heightOfRow: 0), 0)
    }

    @MainActor private func historyTable(for controller: HistoryWindowController) throws -> NSTableView {
        func table(in view: NSView) -> NSTableView? {
            if let table = view as? NSTableView { return table }
            return view.subviews.lazy.compactMap { table(in: $0) }.first
        }
        return try XCTUnwrap(table(in: try XCTUnwrap(controller.window?.contentView)))
    }

    @MainActor func testEnterAndChooseSelectedRestoreEverySelectedEvent() throws {
        _ = NSApplication.shared
        let controller = HistoryWindowController()
        let delegate = FileSelectionDelegate()
        controller.historyDelegate = delegate
        let first = FileClipboardEvent(Files: ["/first", "/shared"], Pinned: true)
        let second = FileClipboardEvent(Files: ["/second", "/shared"], Pinned: true)
        controller.update(fileEvents: [first, second])
        controller.showHistoryTab("files")
        let window = try XCTUnwrap(controller.window as? HistoryWindow)
        defer { window.orderOut(nil) }
        let table = try historyTable(for: controller)
        table.selectRowIndexes(IndexSet([0, 1]), byExtendingSelection: false)
        XCTAssertEqual(table.selectedRowIndexes, IndexSet([0, 1]))
        window.onEnter?()
        XCTAssertEqual(Set(delegate.restored.map(\.Id)), Set([first.Id, second.Id]))

        delegate.restored = []
        _ = controller.perform(NSSelectorFromString("menuChooseSelected"))
        XCTAssertEqual(Set(delegate.restored.map(\.Id)), Set([first.Id, second.Id]))

        window.onCopy?()
        XCTAssertEqual(Set(delegate.copied.map(\.Id)), Set([first.Id, second.Id]))
        window.onPinnedShortcut?(0)
        XCTAssertEqual(delegate.restored.count, 1, "A pinned shortcut still targets only its own event.")

        delegate.restored = []
        table.deselectAll(nil)
        window.onEnter?()
        XCTAssertTrue(delegate.restored.isEmpty)
    }
}

@MainActor private final class FileSelectionDelegate: HistoryWindowControllerDelegate {
    var restored: [FileClipboardEvent] = []
    var copied: [FileClipboardEvent] = []
    func historyWindow(_ controller: HistoryWindowController, didChooseFileEvents events: [FileClipboardEvent]) { restored = events }
    func historyWindow(_ controller: HistoryWindowController, didCopyFilePaths events: [FileClipboardEvent]) { copied = events }
    func historyWindow(_ controller: HistoryWindowController, didChoose entry: ClipEntry) {}
    func historyWindow(_ controller: HistoryWindowController, didChooseUsingEnter entry: ClipEntry) {}
    func historyWindow(_ controller: HistoryWindowController, didTogglePin entry: ClipEntry) {}
    func historyWindow(_ controller: HistoryWindowController, didDelete entry: ClipEntry) {}
    func historyWindow(_ controller: HistoryWindowController, didEdit entry: ClipEntry, name: String, text: String) {}
    func historyWindow(_ controller: HistoryWindowController, didUpdateProperties entry: ClipEntry, name: String, group: String, text: String, isTemplate: Bool, useQuickCopy: Bool, quickCopyHotkey: HotkeyDescriptor?, quickPasteMode: QuickPasteMode) {}
    func historyWindow(_ controller: HistoryWindowController, didCreateQuickClipWithName name: String, group: String, text: String, isPinned: Bool, isTemplate: Bool) {}
    func historyWindow(_ controller: HistoryWindowController, didCopy entries: [ClipEntry]) {}
    func historyWindow(_ controller: HistoryWindowController, didCopyTextSelection text: String) -> Bool { false }
    func historyWindow(_ controller: HistoryWindowController, didCopyNameAndContent entries: [ClipEntry]) {}
    func historyWindow(_ controller: HistoryWindowController, didCut entries: [ClipEntry]) {}
    func historyWindow(_ controller: HistoryWindowController, didPushToOtherMachines entries: [ClipEntry]) {}
    func historyWindow(_ controller: HistoryWindowController, didMove entries: [ClipEntry], direction: Int) {}
    func historyWindowDidRequestPaste(_ controller: HistoryWindowController, after entry: ClipEntry?) {}
    func historyWindowDidRequestSaveCurrentClipboard(_ controller: HistoryWindowController) {}
    func historyWindowDidRequestImport(_ controller: HistoryWindowController) {}
    func historyWindowDidRequestExport(_ controller: HistoryWindowController) {}
    func historyWindow(_ controller: HistoryWindowController, didRequestWebsiteTitleFor entry: ClipEntry) {}
    func historyWindow(_ controller: HistoryWindowController, didCleanURLTracking entries: [ClipEntry]) {}
    func historyWindow(_ controller: HistoryWindowController, didCleanLinksForSharing entries: [ClipEntry]) {}
    func historyWindow(_ controller: HistoryWindowController, didNormalizeLineEndings entries: [ClipEntry], style: LineEndingStyle) {}
    func historyWindow(_ controller: HistoryWindowController, didSetGroup group: String, for entries: [ClipEntry]) {}
    func historyWindow(_ controller: HistoryWindowController, didTogglePinFileEvent event: FileClipboardEvent) {}
    func historyWindow(_ controller: HistoryWindowController, didDeleteFileEvent event: FileClipboardEvent) {}
    func historyWindow(_ controller: HistoryWindowController, didRequestGoToFileEvent event: FileClipboardEvent) {}
    func historyWindow(_ controller: HistoryWindowController, didMoveFileEvents events: [FileClipboardEvent], direction: Int) {}
    func historyWindowDidRequestClearNormalFileHistory(_ controller: HistoryWindowController) {}
    func historyWindowDidRequestRemoveUnavailableFileHistory(_ controller: HistoryWindowController) {}
    func historyWindow(_ controller: HistoryWindowController, didChangeHistoryTab tab: String) {}
    func historyWindow(_ controller: HistoryWindowController, didChangeHistoryTabOrder order: [String]) {}
    func historyWindow(_ controller: HistoryWindowController, didChangeSortMode sortMode: String, fileHistory: Bool) {}
    func historyWindowDidToggleSortDirection(_ controller: HistoryWindowController, fileHistory: Bool) {}
    func historyWindow(_ controller: HistoryWindowController, didChangeGroupFilter groupFilter: String) {}
    func historyWindow(_ controller: HistoryWindowController, didChangeDeviceFilter deviceFilter: String) {}
    func historyWindowDidDisableDeletionConfirmation(_ controller: HistoryWindowController) {}
    func historyWindowDidRequestPreferences(_ controller: HistoryWindowController) {}
    func historyWindowDidRequestManual(_ controller: HistoryWindowController) {}
    func historyWindowDidRequestUpdateCheck(_ controller: HistoryWindowController) {}
    func historyWindowDidRequestProjectPage(_ controller: HistoryWindowController) {}
    func historyWindowDidRequestDiagnostics(_ controller: HistoryWindowController) {}
    func historyWindowDidRequestSecrets(_ controller: HistoryWindowController) {}
    func historyWindowDidHide(_ controller: HistoryWindowController) {}
}

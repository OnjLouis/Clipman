import AppKit
import ClipmanCore

@MainActor
final class HistoryForeground: NSObject, NSApplicationDelegate, NSMenuDelegate, HistoryWindowControllerDelegate, SecretsWindowControllerDelegate, SecretsWindowDataSource, PreferencesWindowControllerDelegate {
    static let bundleIdentifier = "com.andrelouis.clipman.history"
    private let history = HistoryWindowController()
    private let hotkeys = HotkeyManager()
    private var transport: HistoryProcessTransport<HistoryEvent, HistoryCommand>?
    private var historyEntries: [String: ClipEntry] = [:]
    private var steadyStatus = "Ready."
    private var applyingConfiguration = false
    private var closing = false
    private var secretsWindow: SecretsWindowController?
    private var preferencesWindow: PreferencesWindowController?
    private var syncRulesWindow: SyncRulesWindowController?
    private var syncRulesPresentation: SyncRulesPresentation?
    private var savePreferencesCompletion: ((Bool) -> Void)?
    private var saveRulesCompletion: ((String?) -> Void)?
    private var secretRows: [SecretSummary] = []
    private var detailRequests: [UUID: (SecretEntry?) -> Void] = [:]
    private var saveRequests: [UUID: (Result<Void, Error>) -> Void] = [:]

    func applicationDidFinishLaunching(_ notification: Notification) {
        guard ProcessInfo.processInfo.arguments.contains("--clipman-history-process"),
              let channel = try? HistoryProcessTransport<HistoryEvent, HistoryCommand>(
                input: .standardInput, output: .standardOutput
              ) else {
            NSApplication.shared.terminate(nil)
            return
        }
        transport = channel
        hotkeys.captureChanged = { [weak self] in self?.send(.captureHotkey($0)) }
        history.historyDelegate = self
        history.configureSteadyStatusProvider { [weak self] in self?.steadyStatus ?? "Ready." }
        ContextHelp.shared.install(openManual: { [weak self] in self?.send(.manual) })
        ClipmanMenus.install(for: self)
        NotificationCenter.default.addObserver(self, selector: #selector(auxiliaryWindowWillClose(_:)),
                                               name: NSWindow.willCloseNotification, object: nil)
        NotificationCenter.default.addObserver(self, selector: #selector(editingFocusChanged(_:)),
                                               name: NSWindow.didBecomeKeyNotification, object: nil)
        NotificationCenter.default.addObserver(self, selector: #selector(editingFocusChanged(_:)),
                                               name: NSControl.textDidBeginEditingNotification, object: nil)
        NotificationCenter.default.addObserver(self, selector: #selector(editingFocusChanged(_:)),
                                               name: NSControl.textDidEndEditingNotification, object: nil)
        channel.start(onMessage: { [weak self] in self?.receive($0) },
                      onEnd: { NSApplication.shared.terminate(nil) })
        send(.ready)
    }

    func applicationWillTerminate(_ notification: Notification) {
        ContextHelp.shared.stop()
        NotificationCenter.default.removeObserver(self)
        transport?.close()
    }

    private func send(_ command: HistoryCommand) {
        guard !applyingConfiguration, !closing else { return }
        transport?.send(command)
    }

    func applyConfiguration(_ value: HistoryConfiguration) {
        applyingConfiguration = true
        defer { applyingConfiguration = false }
        ClipmanMenus.updateMonitoringItem(hotkey: value.toggleMonitoring)
        history.configureSort(
            textSortMode: value.textSort, textDescending: value.textDescending,
            fileSortMode: value.fileSort, fileDescending: value.fileDescending,
            selectedTab: value.legacyTab, selectedHistoryTab: value.tab, historyTabOrder: value.order,
            linksHistoryEnabled: value.links, richTextHistoryEnabled: value.richText,
            groupFilter: value.group, historyFilterType: value.filter, deviceFilter: value.device,
            confirmDeletions: value.confirmation
        )
        history.configureQuickCopy(
            showHistoryHotkey: value.showHistory, toggleMonitoringHotkey: value.toggleMonitoring,
            saveCurrentClipboardHotkey: value.saveClipboard, quickClipHotkey: value.quickClip,
            quickCopyHotkeys: value.copies, quickPasteModes: value.pasteModes
        )
    }

    private func receive(_ event: HistoryEvent) {
        guard !closing else { return }
        switch event {
        case .configuration(let value):
            applyConfiguration(value)
        case .entries(let delta):
            guard let next = delta.applying(to: historyEntries) else {
                closeSession()
                return
            }
            historyEntries = Dictionary(next.map { ($0.Id, $0) }, uniquingKeysWith: { _, newer in newer })
            history.update(entries: next)
            send(.entriesApplied(sequence: delta.sequence, count: next.count))
        case .files(let events):
            history.update(fileEvents: events)
        case .status(let status):
            steadyStatus = status
            history.refreshSteadyStatus()
        case .feedback(let message):
            history.reportPasteStatus(message)
        case .show(let tab):
            NSApp.unhide(nil)
            if let tab { history.showHistoryTab(tab) }
            if !history.restoreEntryEditor() { history.showWindow(nil) }
        case .hide:
            if history.isHistoryVisible { history.hide() }
            else { closeIfIdle() }
        case .quickClip(let closeAfter):
            if history.hasEntryEditor {
                if history.isEntryEditorFocused { history.hide() }
                else { history.restoreEntryEditor() }
                return
            }
            NSApp.unhide(nil)
            if !history.isHistoryVisible { history.showWindow(nil) }
            history.showQuickClip()
            if closeAfter { history.hide() }
        case .secrets(let rows):
            secretRows = rows
            if secretsWindow == nil {
                secretsWindow = SecretsWindowController(store: self)
                secretsWindow?.secretsDelegate = self
            }
            secretsWindow?.showWindow(nil)
        case .closeSecrets:
            secretsWindow?.close()
        case .secretDetails(let secret, let request):
            detailRequests.removeValue(forKey: request)?(secret)
        case .secretResult(let rows, let message, let request):
            secretRows = rows
            if let message {
                saveRequests.removeValue(forKey: request)?(.failure(SecretRequestError(message: message)))
            } else {
                saveRequests.removeValue(forKey: request)?(.success(()))
            }
        case .preferences(let configuration):
            showPreferencesWindow(configuration)
        case .preferencesSaved(let succeeded):
            let completion = savePreferencesCompletion
            savePreferencesCompletion = nil
            completion?(succeeded)
        case .syncRules(let presentation):
            showSyncRulesWindow(presentation)
        case .syncRulesSaved(let reason):
            let completion = saveRulesCompletion
            saveRulesCompletion = nil
            completion?(reason)
        case .notice(let title, let message):
            let alert = NSAlert()
            alert.messageText = title
            alert.informativeText = message
            alert.addButton(withTitle: "OK")
            alert.runModal()
            closeIfIdle()
        }
    }

    private func closeSession() {
        guard !closing else { return }
        send(.closed)
        closing = true
        guard let transport else {
            NSApplication.shared.terminate(nil)
            return
        }
        transport.closeAfterSending { NSApplication.shared.terminate(nil) }
    }

    func menuNeedsUpdate(_ menu: NSMenu) {
        ClipmanMenus.update(menu, for: self, history: history)
    }

    @objc private func editingFocusChanged(_ notification: Notification) {
        DispatchQueue.main.async { [weak self] in
            guard let self else { return }
            for item in NSApp.mainMenu?.items ?? [] {
                guard let menu = item.submenu, menu.delegate === self else { continue }
                self.menuNeedsUpdate(menu)
            }
        }
    }

    @objc private func showAbout(_ sender: Any?) { send(.about) }
    @objc private func showPreferences(_ sender: Any?) { send(.preferences) }
    @objc private func checkForUpdates(_ sender: Any?) { send(.updateCheck) }
    @objc private func showSecrets(_ sender: Any?) { send(.secrets) }
    @objc private func toggleMonitoring(_ sender: Any?) { send(.toggleMonitoring) }
    @objc private func hideClipman(_ sender: Any?) {
        let historyWasVisible = history.isHistoryVisible
        secretsWindow?.close()
        for window in auxiliaryWindows where window.isVisible { window.orderOut(sender) }
        if historyWasVisible { history.hide() }
        else { closeIfIdle() }
    }
    @objc private func quit(_ sender: Any?) { send(.quitClipman); closeSession() }
    @objc private func showHistory(_ sender: Any?) { send(.showHistory(tab: nil)) }
    @objc private func showFileHistory(_ sender: Any?) { send(.showHistory(tab: HistoryTabID.files)) }
    @objc private func minimizeFrontWindow(_ sender: Any?) { NSApp.keyWindow?.miniaturize(sender) }
    @objc private func closeFrontWindow(_ sender: Any?) { NSApp.keyWindow?.performClose(sender) }
    @objc private func showContextHelp(_ sender: Any?) { ContextHelp.shared.show() }
    @objc private func openManual(_ sender: Any?) { send(.manual) }
    @objc private func openVersionHistory(_ sender: Any?) { send(.versionHistory) }
    @objc private func openProjectPage(_ sender: Any?) { send(.projectPage) }
    @objc private func openContactPage(_ sender: Any?) { send(.contact) }
    @objc private func openDonatePage(_ sender: Any?) { send(.donate) }
    @objc private func showDiagnostics(_ sender: Any?) { send(.diagnostics) }
    @objc private func openSettingsFolder(_ sender: Any?) { send(.settingsFolder) }
    @objc private func showQuickClip(_ sender: Any?) { history.showQuickClip() }
    @objc private func saveCurrentClipboard(_ sender: Any?) { send(.saveClipboard) }

    func historyWindow(_ controller: HistoryWindowController, didChoose entry: ClipEntry) { send(.choose(entry.Id, usingEnter: false)) }
    func historyWindow(_ controller: HistoryWindowController, didChooseUsingEnter entry: ClipEntry) { send(.choose(entry.Id, usingEnter: true)) }
    func historyWindow(_ controller: HistoryWindowController, didTogglePin entry: ClipEntry) { send(.togglePin(entry.Id)) }
    func historyWindow(_ controller: HistoryWindowController, didDelete entry: ClipEntry) { send(.delete(entry.Id)) }
    func historyWindow(_ controller: HistoryWindowController, didEdit entry: ClipEntry, name: String, text: String) {
        send(.edit(entry.Id, name: name, text: text))
    }
    func historyWindow(_ controller: HistoryWindowController, didUpdateProperties entry: ClipEntry, name: String, group: String, text: String, isTemplate: Bool, useQuickCopy: Bool, quickCopyHotkey: HotkeyDescriptor?, quickPasteMode: QuickPasteMode) {
        send(.properties(entry.Id, name: name, group: group, text: text, template: isTemplate,
                         quickCopy: useQuickCopy, hotkey: quickCopyHotkey, mode: quickPasteMode))
    }
    func historyWindow(_ controller: HistoryWindowController, didCreateQuickClipWithName name: String, group: String, text: String, isPinned: Bool, isTemplate: Bool) {
        send(.quickClip(name: name, group: group, text: text, pinned: isPinned, template: isTemplate))
    }
    func historyWindow(_ controller: HistoryWindowController, didCopy entries: [ClipEntry]) { send(.copy(entries.map(\.Id))) }
    func historyWindow(_ controller: HistoryWindowController, didCopyTextSelection text: String) -> Bool {
        guard transport != nil, !closing else { return false }
        send(.copySelection(text))
        return true
    }
    func historyWindow(_ controller: HistoryWindowController, didCopyNameAndContent entries: [ClipEntry]) { send(.copyNameAndContent(entries.map(\.Id))) }
    func historyWindow(_ controller: HistoryWindowController, didCut entries: [ClipEntry]) { send(.cut(entries.map(\.Id))) }
    func historyWindow(_ controller: HistoryWindowController, didPushToOtherMachines entries: [ClipEntry]) { send(.push(entries.map(\.Id))) }
    func historyWindow(_ controller: HistoryWindowController, didMove entries: [ClipEntry], direction: Int) {
        guard let first = entries.first else { return }
        send(.move(entries.map(\.Id), direction: direction, visibleIDs: controller.visibleEntryIDsForMove(pinned: first.Pinned)))
    }
    func historyWindowDidRequestPaste(_ controller: HistoryWindowController, after entry: ClipEntry?) {
        send(.paste(after: entry?.Id, richText: controller.isShowingRichTextHistory))
    }
    func historyWindowDidRequestSaveCurrentClipboard(_ controller: HistoryWindowController) { send(.saveClipboard) }
    func historyWindowDidRequestImport(_ controller: HistoryWindowController) { send(.importHistory) }
    func historyWindowDidRequestExport(_ controller: HistoryWindowController) { send(.exportHistory) }
    func historyWindow(_ controller: HistoryWindowController, didRequestWebsiteTitleFor entry: ClipEntry) { send(.websiteTitle(entry.Id)) }
    func historyWindow(_ controller: HistoryWindowController, didCleanURLTracking entries: [ClipEntry]) { send(.cleanTracking(entries.map(\.Id))) }
    func historyWindow(_ controller: HistoryWindowController, didCleanLinksForSharing entries: [ClipEntry]) { send(.cleanForSharing(entries.map(\.Id))) }
    func historyWindow(_ controller: HistoryWindowController, didNormalizeLineEndings entries: [ClipEntry], style: LineEndingStyle) {
        send(.normalizeLineEndings(entries.map(\.Id), style: style))
    }
    func historyWindow(_ controller: HistoryWindowController, didSetGroup group: String, for entries: [ClipEntry]) { send(.setGroup(group, ids: entries.map(\.Id))) }
    func historyWindow(_ controller: HistoryWindowController, didChooseFileEvents events: [FileClipboardEvent]) { send(.chooseFiles(events.map(\.Id))) }
    func historyWindow(_ controller: HistoryWindowController, didTogglePinFileEvent event: FileClipboardEvent) { send(.toggleFilePin(event.Id)) }
    func historyWindow(_ controller: HistoryWindowController, didDeleteFileEvent event: FileClipboardEvent) { send(.deleteFile(event.Id)) }
    func historyWindow(_ controller: HistoryWindowController, didCopyFilePaths events: [FileClipboardEvent]) { send(.copyFilePaths(events.map(\.Id))) }
    func historyWindow(_ controller: HistoryWindowController, didRequestGoToFileEvent event: FileClipboardEvent) { send(.goToFile(event.Id)) }
    func historyWindow(_ controller: HistoryWindowController, didMoveFileEvents events: [FileClipboardEvent], direction: Int) {
        send(.moveFiles(events.map(\.Id), direction: direction))
    }
    func historyWindowDidRequestClearNormalFileHistory(_ controller: HistoryWindowController) { send(.clearFiles) }
    func historyWindowDidRequestRemoveUnavailableFileHistory(_ controller: HistoryWindowController) { send(.removeUnavailableFiles) }
    func historyWindow(_ controller: HistoryWindowController, didChangeHistoryTab tab: String) { send(.tab(tab)) }
    func historyWindow(_ controller: HistoryWindowController, didChangeHistoryTabOrder order: [String]) { send(.tabOrder(order)) }
    func historyWindow(_ controller: HistoryWindowController, didChangeSortMode sortMode: String, fileHistory: Bool) { send(.sort(sortMode, fileHistory: fileHistory)) }
    func historyWindowDidToggleSortDirection(_ controller: HistoryWindowController, fileHistory: Bool) { send(.toggleSortDirection(fileHistory: fileHistory)) }
    func historyWindow(_ controller: HistoryWindowController, didChangeGroupFilter group: String) { send(.groupFilter(group)) }
    func historyWindow(_ controller: HistoryWindowController, didChangeDeviceFilter deviceFilter: String) { send(.deviceFilter(deviceFilter)) }
    func historyWindowDidDisableDeletionConfirmation(_ controller: HistoryWindowController) { send(.disableDeletionConfirmation) }
    func historyWindowDidRequestPreferences(_ controller: HistoryWindowController) { send(.preferences) }
    func historyWindowDidRequestManual(_ controller: HistoryWindowController) { send(.manual) }
    func historyWindowDidRequestUpdateCheck(_ controller: HistoryWindowController) { send(.updateCheck) }
    func historyWindowDidRequestProjectPage(_ controller: HistoryWindowController) { send(.projectPage) }
    func historyWindowDidRequestDiagnostics(_ controller: HistoryWindowController) { send(.diagnostics) }
    func historyWindowDidRequestSecrets(_ controller: HistoryWindowController) { send(.secrets) }
    func historyWindowDidHide(_ controller: HistoryWindowController) {
        send(.historyHidden(otherWindowsVisible: auxiliaryWindows.contains(where: \.isVisible)))
        closeIfIdle()
    }

    func entries() -> [SecretEntry] { secretRows.map(\.displayEntry) }

    func loadEntry(id: String, completion: @escaping (SecretEntry?) -> Void) {
        let request = UUID()
        detailRequests[request] = completion
        send(.secretDetails(id, request: request))
    }

    func saveEntry(_ entry: SecretEntry, completion: @escaping (Result<Void, Error>) -> Void) {
        let request = UUID()
        saveRequests[request] = completion
        send(.saveSecret(entry, request: request))
    }

    func deleteEntry(id: String, completion: @escaping (Result<Void, Error>) -> Void) {
        let request = UUID()
        saveRequests[request] = completion
        send(.deleteSecret(id, request: request))
    }

    func secretsWindow(_ controller: SecretsWindowController, quickPaste secret: SecretEntry) {
        send(.quickPasteSecret(secret.Id))
    }

    func secretsWindowDidChangeSecrets(_ controller: SecretsWindowController) {}

    private var auxiliaryWindows: [NSWindow] {
        [secretsWindow?.window, preferencesWindow?.window, syncRulesWindow?.window].compactMap { $0 }
    }

    private func closeIfIdle() {
        guard !history.isHistoryVisible, !history.hasEntryEditor,
              !auxiliaryWindows.contains(where: \.isVisible),
              NSApp.modalWindow == nil else { return }
        closeSession()
    }

    @objc private func auxiliaryWindowWillClose(_ notification: Notification) {
        guard let window = notification.object as? NSWindow, auxiliaryWindows.contains(where: { $0 === window }) else {
            return
        }
        if window === secretsWindow?.window {
            send(.secretsClosed)
            secretRows.removeAll()
            detailRequests.removeAll()
            saveRequests.removeAll()
        }
        DispatchQueue.main.async { [weak self] in self?.closeIfIdle() }
    }

    private func showPreferencesWindow(_ value: PreferencesPresentation) {
        let settings = value.payload.settings
        if preferencesWindow == nil {
            preferencesWindow = PreferencesWindowController(
                settings: settings, historyIsEncrypted: value.encrypted,
                rememberedPasswordExists: value.rememberedPasswordExists, databasePasswordAvailable: value.passwordAvailable
            )
            preferencesWindow?.preferencesDelegate = self
        } else {
            preferencesWindow?.update(settings: settings, historyIsEncrypted: value.encrypted,
                                      rememberedPasswordExists: value.rememberedPasswordExists,
                                      databasePasswordAvailable: value.passwordAvailable)
        }
        preferencesWindow?.showWindow(nil)
        preferencesWindow?.window?.makeKeyAndOrderFront(nil)
        NSApplication.shared.activate(ignoringOtherApps: true)
    }

    func preferencesWindow(_ controller: PreferencesWindowController, didUpdate settings: ClipmanSettings,
                           passwordToSave: String?, completion: @escaping (Bool) -> Void) {
        savePreferencesCompletion = completion
        send(.savePreferences(PreferencesPayload(settings), password: passwordToSave))
    }

    func preferencesWindowShowSyncRules(_ controller: PreferencesWindowController) {
        send(.syncRules)
    }

    private func showSyncRulesWindow(_ presentation: SyncRulesPresentation) {
        syncRulesPresentation = presentation
        if syncRulesWindow == nil {
            syncRulesWindow = SyncRulesWindowController(loadPresentation: { [weak self] in
                self?.syncRulesPresentation ?? presentation
            }, persist: { [weak self] document, completion in
                self?.saveRulesCompletion = completion
                self?.send(.saveSyncRules(document))
            })
        }
        syncRulesWindow?.showWindow(nil)
    }

    private struct SecretRequestError: LocalizedError {
        let message: String
        var errorDescription: String? { message }
    }
}

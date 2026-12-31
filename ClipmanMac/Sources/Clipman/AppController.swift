import AppKit
import ApplicationServices
import Carbon
import ClipmanCore
import UniformTypeIdentifiers

private enum ExportPasswordChoice {
    case current
    case password(String)
    case none
}


@MainActor
final class AppController: NSObject, NSApplicationDelegate, NSMenuDelegate, ClipStoreDelegate, FileHistoryStoreDelegate, ClipboardMonitorDelegate, HistoryWindowControllerDelegate, PreferencesWindowControllerDelegate, SecretsWindowControllerDelegate {
    private let settingsStore = SettingsStore()
    private let keychain = KeychainPasswordStore()
    private let serverTokens = ServerTokenStore(keychain: KeychainPasswordStore(service: "Clipman.server.token"))
    private let monitor = ClipboardMonitor()
    private var clipMergeDetector = ClipMergeDetector()
    private let hotkeys = HotkeyManager()
    private let startup = StartupService(debugLogger: { RuntimeLogger.debug($0) })
    private let updates = UpdateService()
    private lazy var sounds = SoundService(applicationSupportURL: settingsStore.applicationSupportURL)
    private var settings: ClipmanSettings!
    private var store: ClipStore!
    private var fileStore: FileHistoryStore!
    private var secretStore: SecretStore!
    private var statusItem: NSStatusItem!
    private var historyWindow: HistoryWindowController!
    private var historyProcess: HistoryProcess?
    private var pendingHistoryTab: String?
    private var pendingHistoryShow = false
    private var pendingQuickClip: Bool?
    private var pendingForegroundEvent: HistoryEvent?
    private var remoteHistoryVisible = false
    private var remoteSecretsAuthorized = false
    private var pendingRemoteSecretPaste: String?
    private var standaloneUnlock: StandaloneUnlock?
    private var preferencesWindow: PreferencesWindowController?
    private var secretsWindow: SecretsWindowController?
    private var syncRulesWindow: SyncRulesWindowController?
	private var openManagedWindowIDs = Set<ObjectIdentifier>()
	private var emptyActivationPending = false
    private var previousFrontmostProcessIdentifier: pid_t?
    private var pasteAfterHistoryHide = false
    private var lastPasteTargetInspection = "Not checked"
    private var lastReceivedHistoryTab = HistoryTabID.text
    private var receivedHistoryTabPending = false
    private var sessionDatabasePassword = ""
    private var sessionPasswordDatabasePath = ""
    private var cancelledPasswordPaths = Set<String>()
    private var remoteClipboardBaseline: (id: String, stamp: Int64)?
    private var updateTimer: Timer?
    private var serverRecoveryTimer: Timer?
    private var storageUnavailableReasons: [String: String] = [:]
    private var serverSyncWarning = ""
    private var monitoringPausedForStorage = false
    private var databaseErrorAlertShown = false
    private var databasePasswordRecoveryInProgress = false
    private var websiteTitleFetches = Set<String>()
    private var automaticWebsiteTitleQueue: [(id: String, text: String, host: String)] = []
    private var automaticWebsiteTitleFetchRunning = false
    private var initialTextHistoryResultLogged = false
    private var initialFileHistoryResultLogged = false

    private var storageUnavailableReason: String {
        storageUnavailableReasons.values.sorted().joined(separator: "; ")
    }

    private var statusWarningReason: String {
        ([storageUnavailableReason, serverSyncWarning].filter { !$0.isEmpty }).joined(separator: "; ")
    }

    func applicationDidFinishLaunching(_ notification: Notification) {
        ContextHelp.shared.install(openManual: { [weak self] in self?.openManual(nil) })
        RuntimeLogger.debug("Application launch callback entered.")
        guard enforceSingleRunningInstance() else {
            RuntimeLogger.debug("Application launch stopped because another Clipman instance remained active.")
            NSApp.terminate(nil)
            return
        }
        RuntimeLogger.debug("Single-instance check passed.")

        do {
            settings = try settingsStore.load()
        } catch {
            RuntimeLogger.debug("Settings load failed.", details: "errorType=\(String(describing: type(of: error)))")
            let alert = NSAlert()
            alert.messageText = "Clipman could not open its data folder"
            alert.informativeText = error.localizedDescription
            alert.alertStyle = .critical
            alert.addButton(withTitle: "Close")
            alert.runModal()
            NSApp.terminate(nil)
            return
        }
        RuntimeLogger.debug(
            "Settings loaded.",
            details: "storageMode=\(settings.storageMode) monitoring=\(settings.monitoringEnabled) runAtLogin=\(settings.runAtStartup) rememberPassword=\(settings.rememberDatabasePassword)"
        )
        do {
            try migrateServerTokenToKeychainIfNeeded()
        } catch {
            RuntimeLogger.write("Could not migrate the legacy server token.", details: String(describing: type(of: error)))
            showInformationalAlert(title: "Clipman could not migrate the server token",
                                   message: "Check Keychain and settings folder access, then reopen Clipman. \(error.localizedDescription)")
            NSApp.terminate(nil)
            return
        }
        sounds.useDataFolder(settingsStore.dataFolder(for: settings))
        migrateLegacyKeychainPasswordIfNeeded()
        let initialPassword = initialDatabasePassword()
        RuntimeLogger.debug("Initial password lookup completed.", details: "passwordAvailable=\(!initialPassword.isEmpty)")
        seedServerCacheFromConfiguredDatabase()
        RuntimeLogger.debug("Creating history stores.")
        store = ClipStore(databaseURL: textHistoryURL(for: settings), machineName: settings.deviceName)
        store.delegate = self
        store.setDatabaseURL(textHistoryURL(for: settings), password: initialPassword)
        configureTextHistoryServerStorage()
        fileStore = FileHistoryStore(databaseURL: fileHistoryURL(for: settings), machineName: settings.deviceName, password: initialPassword)
        fileStore.delegate = self
        fileStore.load()
        RuntimeLogger.debug("Text and file history loads were scheduled.")
        secretStore = SecretStore(databaseURL: secretsURL(for: settings), passwordProvider: { [weak self] in
            self?.currentDatabasePassword(for: self?.settings.databasePath ?? "") ?? ""
        })

        historyWindow = HistoryWindowController()
        RuntimeLogger.debug("History window controller created.")
        historyWindow.historyDelegate = self
        historyWindow.configureSteadyStatusProvider { [weak self] in
            self?.historySteadyStatusText() ?? "Ready."
        }
        historyWindow.configureSort(
            textSortMode: settings.sortMode,
            textDescending: settings.sortDescending,
            fileSortMode: settings.fileHistorySortMode,
            fileDescending: settings.fileHistorySortDescending,
            selectedTab: settings.lastSelectedTab,
            selectedHistoryTab: settings.lastSelectedHistoryTab,
            historyTabOrder: settings.historyTabOrder,
            linksHistoryEnabled: settings.linksHistoryEnabled,
            richTextHistoryEnabled: settings.richTextHistoryEnabled,
            groupFilter: settings.groupFilter,
            historyFilterType: settings.historyFilterType,
            deviceFilter: settings.deviceFilter,
            confirmDeletions: settings.confirmDeletions
        )
        configureHistoryQuickCopyState()
        configureHistoryProcess()
        sounds.isEnabled = settings.soundsEnabled
        monitor.delegate = self
        monitor.isEnabled = settings.monitoringEnabled
        monitor.ignoredApplications = settings.ignoredApplications
        monitor.captureUniversalClipboard = settings.captureUniversalClipboard
        monitor.includeImagesInRichTextHistory = settings.richTextHistoryEnabled && settings.includeImagesInRichTextHistory
        monitor.clipMergeEnabled = settings.clipMergeEnabled
        monitor.alsoAddCopiedImageFilesToRichTextHistory = EmbeddedImageFileImport.automaticCaptureEnabled(
            richTextHistoryEnabled: settings.richTextHistoryEnabled,
            includeImagesEnabled: settings.includeImagesInRichTextHistory,
            alsoAddCopiedImageFilesEnabled: settings.alsoAddCopiedImageFilesToRichTextHistory
        )
        monitor.start()
        RuntimeLogger.debug("Clipboard monitor started.", details: "enabled=\(monitor.isEnabled)")
        if settings.captureClipboardOnStartup {
            monitor.captureCurrentContents()
        }
        sounds.play(settings.monitoringEnabled ? .on : .off)
        RuntimeLogger.debug("Creating menu-extra status item.")
        buildStatusItem()
        RuntimeLogger.debug(
            "Menu-extra status item created.",
            details: "buttonAvailable=\(statusItem.button != nil) visible=\(statusItem.isVisible)"
        )
        applyStartupRegistration(showErrors: false)
        RuntimeLogger.debug("Startup login-registration maintenance completed.")

        hotkeys.handler = { [weak self] action in
            switch action {
            case .showHistory: self?.toggleHistoryFromHotkey()
            case .toggleMonitoring: self?.toggleMonitoring(nil)
            case .saveCurrentClipboard: self?.saveCurrentClipboard(nil)
            case .quickClip: self?.showQuickClip(nil)
            case .quickCopy(let entryID): self?.quickPasteEntry(id: entryID)
            case .secret(let entryID): self?.quickPasteSecret(id: entryID)
            }
        }
        registerHotkeys()
        RuntimeLogger.debug("Global hotkeys registered.")
        if historyProcess == nil { buildMainMenu() }
        NotificationCenter.default.addObserver(self, selector: #selector(managedWindowWillClose(_:)), name: NSWindow.willCloseNotification, object: nil)
        NotificationCenter.default.addObserver(self, selector: #selector(managedWindowDidBecomeKey(_:)), name: NSWindow.didBecomeKeyNotification, object: nil)
        NotificationCenter.default.addObserver(self, selector: #selector(editingFocusChanged(_:)), name: NSControl.textDidBeginEditingNotification, object: nil)
        NotificationCenter.default.addObserver(self, selector: #selector(editingFocusChanged(_:)), name: NSControl.textDidEndEditingNotification, object: nil)
        RuntimeLogger.debug("Main menu created.")
        scheduleUpdateChecks()
        scheduleServerRecoveryChecks()
        RuntimeLogger.debug("Update and server-recovery schedules configured.")
        if settings.pasteAfterEnter, !CGPreflightPostEventAccess() {
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.75) {
                _ = CGRequestPostEventAccess()
            }
        }
        warnAboutPasswordlessServerConfiguration(initialPassword: initialPassword)
        RuntimeLogger.debug("Application launch callback completed.")
		RuntimeLogger.debug("Quiet launch scheduled.", details: "active=\(NSApp.isActive) policy=\(NSApp.activationPolicy().rawValue)")
		scheduleEmptyActivationDismissal()
    }

	func applicationDidBecomeActive(_ notification: Notification) {
		RuntimeLogger.debug("Application became active.", details: "quietDismissalPending=\(emptyActivationPending) managedWindows=\(openManagedWindowIDs.count)")
		DispatchQueue.main.async { [weak self] in
			self?.dismissPendingEmptyActivation()
		}
	}

    private func warnAboutPasswordlessServerConfiguration(initialPassword: String) {
        guard isServerStorageEnabled(settings),
              !settings.serverUrl.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty,
              !settings.serverToken.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty,
              initialPassword.isEmpty else { return }

        DispatchQueue.main.async { [weak self] in
            guard let self else { return }
            self.showInformationalAlert(
                title: "Clipman Server History Password",
                message: "Clipman Server now requires a history password. Server synchronization has not started, and your local cached history has not been changed. Open Storage and Password preferences and enter a unique password shared only with your own Clipman clients."
            )
            self.showPreferences(nil)
        }
    }

    private func enforceSingleRunningInstance() -> Bool {
        RuntimeLogger.debug("Checking for another running Clipman instance.")
        let currentPID = ProcessInfo.processInfo.processIdentifier
        let bundleIdentifier = Bundle.main.bundleIdentifier ?? "com.andrelouis.clipman"
        let otherInstances = NSRunningApplication.runningApplications(withBundleIdentifier: bundleIdentifier)
            .filter { $0.processIdentifier != currentPID && !$0.isTerminated }
        RuntimeLogger.debug("Single-instance query completed.", details: "otherInstanceCount=\(otherInstances.count)")
        guard let existing = otherInstances.first else {
            return true
        }

        RuntimeLogger.debug("Presenting the existing-instance confirmation.")
        let alert = NSAlert()
        alert.messageText = "Clipman is already running"
        alert.informativeText = "Another copy of Clipman is already running. Running two copies at the same time can cause duplicate clipboard monitoring and database conflicts. Quit the existing copy and continue with this one?"
        alert.addButton(withTitle: "Quit Existing and Continue")
        alert.addButton(withTitle: "Cancel")
        let response = alert.runModal()
        RuntimeLogger.debug("Existing-instance confirmation completed.", details: "continueRequested=\(response == .alertFirstButtonReturn)")
        guard response == .alertFirstButtonReturn else {
            return false
        }

        RuntimeLogger.debug("Requesting termination of the existing Clipman instance.")
        existing.terminate()
        let deadline = Date().addingTimeInterval(5)
        while !existing.isTerminated && Date() < deadline {
            RunLoop.current.run(mode: .default, before: Date().addingTimeInterval(0.1))
        }
        if existing.isTerminated {
            RuntimeLogger.debug("The existing Clipman instance terminated.")
            return true
        }

        RuntimeLogger.debug("The existing Clipman instance did not terminate within five seconds.")
        let failedAlert = NSAlert()
        failedAlert.messageText = "Could Not Quit Existing Clipman"
        failedAlert.informativeText = "The existing Clipman copy did not close. This copy will quit so two clipboard monitors do not run at the same time."
        failedAlert.addButton(withTitle: "OK")
        failedAlert.runModal()
        return false
    }

    func applicationWillTerminate(_ notification: Notification) {
        ContextHelp.shared.stop()
        RuntimeLogger.debug("Application termination started.")
        NotificationCenter.default.removeObserver(self)
        historyProcess?.stop()
        standaloneUnlock?.cancel()
        monitor.stop()
        hotkeys.unregisterAll()
        updateTimer?.invalidate()
        serverRecoveryTimer?.invalidate()
        RuntimeLogger.debug("Application termination cleanup completed.")
    }

	func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows: Bool) -> Bool {
		guard !hasVisibleWindows else { return true }
		guard let window = managedWindows.first(where: { openManagedWindowIDs.contains(ObjectIdentifier($0)) }) else {
			scheduleEmptyActivationDismissal()
			return false
		}
		presentManagedWindow(window) {
			if window.isMiniaturized { window.deminiaturize(nil) }
			window.makeKeyAndOrderFront(nil)
		}
		return false
	}

	private var managedWindows: [NSWindow] {
		[historyWindow?.window, preferencesWindow?.window, secretsWindow?.window, syncRulesWindow?.window].compactMap { $0 }
	}

	private func scheduleEmptyActivationDismissal() {
		emptyActivationPending = true
		DispatchQueue.main.asyncAfter(deadline: .now() + 0.1) { [weak self] in
			self?.dismissPendingEmptyActivation()
		}
	}

	private func dismissPendingEmptyActivation() {
		RuntimeLogger.debug("Quiet activation checked.", details: "pending=\(emptyActivationPending) active=\(NSApp.isActive) managedWindows=\(openManagedWindowIDs.count) modal=\(NSApp.modalWindow != nil)")
		guard emptyActivationPending, openManagedWindowIDs.isEmpty, NSApp.modalWindow == nil else { return }
		emptyActivationPending = false
		NSApp.hide(nil)
		let changed = NSApp.setActivationPolicy(.accessory)
		RuntimeLogger.debug("Empty launch dismissed.", details: "policyChanged=\(changed) policy=\(NSApp.activationPolicy().rawValue) active=\(NSApp.isActive) hidden=\(NSApp.isHidden)")
	}

	private func presentManagedWindow(_ window: NSWindow?, _ present: () -> Void) {
		if let window { openManagedWindowIDs.insert(ObjectIdentifier(window)) }
		emptyActivationPending = false
		NSApp.unhide(nil)
		if historyProcess == nil, NSApp.activationPolicy() != .regular {
			guard NSApp.setActivationPolicy(.regular) else {
				RuntimeLogger.debug("Could not show Clipman in the Dock while opening a window.")
				present()
				return
			}
			buildMainMenu()
		}
		present()
		_ = NSRunningApplication.current.activate(options: [.activateIgnoringOtherApps, .activateAllWindows])
		refreshNativeMenus()
		DispatchQueue.main.async { [weak self] in
			guard let self, !self.openManagedWindowIDs.isEmpty,
				NSApp.isActive, NSApp.activationPolicy() == .regular,
				!NSRunningApplication.current.ownsMenuBar else { return }
			// AppKit can finish the accessory-to-regular transition after the window appears.
			self.buildMainMenu()
		}
	}

	private func updateActivationPolicyForWindows() {
		guard openManagedWindowIDs.isEmpty, NSApp.activationPolicy() != .accessory else { return }
		_ = NSApp.setActivationPolicy(.accessory)
	}

	@objc private func managedWindowDidBecomeKey(_ notification: Notification) {
		guard let window = notification.object as? NSWindow,
			managedWindows.contains(where: { $0 === window }) else { return }
		refreshNativeMenus()
	}

	@objc private func editingFocusChanged(_ notification: Notification) {
		DispatchQueue.main.async { [weak self] in
			self?.refreshNativeMenus()
		}
	}

	private func refreshNativeMenus() {
		guard let menu = NSApp.mainMenu else { return }
		for item in menu.items where ["File", "Edit", "Actions", "Groups", "Quick Paste", "View"].contains(item.title) {
			if let submenu = item.submenu { menuNeedsUpdate(submenu) }
		}
	}

	@objc private func managedWindowWillClose(_ notification: Notification) {
		guard let window = notification.object as? NSWindow,
			managedWindows.contains(where: { $0 === window }) else { return }
		openManagedWindowIDs.remove(ObjectIdentifier(window))
		DispatchQueue.main.async { [weak self] in
			self?.updateActivationPolicyForWindows()
		}
	}

    private func buildStatusItem() {
        statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        updateStatusItem()
        rebuildMenu()
    }

    private func updateStatusItem() {
        guard let button = statusItem?.button else { return }
        let title = settings.monitoringEnabled ? "Clipman: On" : "Clipman: Off"
        button.title = title
		// Give VoiceOver the full name and state once, without a second accessibility title.
		button.setAccessibilityLabel(title)
		button.setAccessibilityTitle(nil)
		button.toolTip = statusWarningReason.isEmpty ? nil : "Clipman: \(statusWarningReason)"
        ClipmanMenus.updateMonitoringItem(
            hotkey: settings.toggleMonitoringHotkey,
            title: settings.monitoringEnabled ? "Turn Monitoring Off" : "Turn Monitoring On",
            enabled: storageUnavailableReason.isEmpty
        )
    }

    private func buildMainMenu() {
        ClipmanMenus.install(for: self)
        updateStatusItem()
        refreshNativeMenus()
    }

    func menuNeedsUpdate(_ menu: NSMenu) {
        ClipmanMenus.update(menu, for: self, history: historyWindow)
    }

	@objc private func closeFrontWindow(_ sender: Any?) {
		NSApp.keyWindow?.performClose(sender)
	}

	@objc private func hideClipman(_ sender: Any?) {
		let historyIsOpen = historyWindow.window.map { openManagedWindowIDs.contains(ObjectIdentifier($0)) } ?? false
		for window in managedWindows where window !== historyWindow.window && openManagedWindowIDs.contains(ObjectIdentifier(window)) {
			window.orderOut(nil)
			openManagedWindowIDs.remove(ObjectIdentifier(window))
		}
		if historyIsOpen {
			historyWindow.hide()
		} else {
			updateActivationPolicyForWindows()
			NSApp.deactivate()
		}
	}

	@objc private func minimizeFrontWindow(_ sender: Any?) {
		NSApp.keyWindow?.miniaturize(sender)
	}

    private func rebuildMenu() {
        guard statusItem != nil else { return }
        let menu = NSMenu(title: "Clipman")
        if !storageUnavailableReason.isEmpty {
            let item = NSMenuItem(title: "Storage unavailable", action: nil, keyEquivalent: "")
            item.isEnabled = false
            menu.addItem(item)
            menu.addItem(NSMenuItem(title: "Retry Storage", action: #selector(retryStorage(_:)), keyEquivalent: ""))
            menu.addItem(.separator())
        } else if !serverSyncWarning.isEmpty {
            let item = NSMenuItem(title: "Server sync unavailable", action: nil, keyEquivalent: "")
            item.isEnabled = false
            menu.addItem(item)
            menu.addItem(NSMenuItem(title: "Retry Server Sync", action: #selector(retryStorage(_:)), keyEquivalent: ""))
            menu.addItem(.separator())
        }
		menu.addItem(NSMenuItem(title: "Show or Hide History (\(settings.showHistoryHotkey.description))", action: #selector(toggleHistoryFromStatusMenu(_:)), keyEquivalent: ""))
        let monitorTitle = storageUnavailableReason.isEmpty
            ? (settings.monitoringEnabled ? "Turn Monitoring Off" : "Turn Monitoring On")
            : "Monitoring Paused Until Storage Returns"
        menu.addItem(NSMenuItem(title: "\(monitorTitle) (\(settings.toggleMonitoringHotkey.description))", action: #selector(toggleMonitoring(_:)), keyEquivalent: ""))
        menu.addItem(NSMenuItem(title: "Save Current Clipboard to History", action: #selector(saveCurrentClipboard(_:)), keyEquivalent: ""))
        menu.addItem(NSMenuItem(title: "New Quick Clip...", action: #selector(showQuickClip(_:)), keyEquivalent: ""))
        let statusSecretsItem = NSMenuItem(title: "Secrets...", action: #selector(showSecrets(_:)), keyEquivalent: "e")
        statusSecretsItem.keyEquivalentModifierMask = [.command, .shift]
        menu.addItem(statusSecretsItem)
        menu.addItem(NSMenuItem(title: "Open Manual", action: #selector(openManual(_:)), keyEquivalent: ""))
        menu.addItem(.separator())
        menu.addItem(NSMenuItem(title: "Check for Updates...", action: #selector(checkForUpdates(_:)), keyEquivalent: ""))
        menu.addItem(NSMenuItem(title: "Version History...", action: #selector(openVersionHistory(_:)), keyEquivalent: ""))
        menu.addItem(NSMenuItem(title: "Project Page", action: #selector(openProjectPage(_:)), keyEquivalent: ""))
        menu.addItem(NSMenuItem(title: "Contact", action: #selector(openContactPage(_:)), keyEquivalent: ""))
        menu.addItem(NSMenuItem(title: "Donate", action: #selector(openDonatePage(_:)), keyEquivalent: ""))
        menu.addItem(NSMenuItem(title: "Diagnostics...", action: #selector(showDiagnostics(_:)), keyEquivalent: ""))
        menu.addItem(NSMenuItem(title: "Open Settings Folder", action: #selector(openSettingsFolder(_:)), keyEquivalent: ""))
        menu.addItem(.separator())
        menu.addItem(NSMenuItem(title: "Preferences...", action: #selector(showPreferences(_:)), keyEquivalent: ","))
        menu.addItem(NSMenuItem(title: "About Clipman", action: #selector(showAbout(_:)), keyEquivalent: ""))
        menu.addItem(.separator())
        menu.addItem(NSMenuItem(title: "Quit Clipman", action: #selector(quit(_:)), keyEquivalent: "q"))
        for item in menu.items {
            item.target = self
        }
        statusItem.menu = menu
    }

    @objc private func showHistory(_ sender: Any?) {
        if let historyProcess {
            let tab = settings.dynamicHistoryMode && receivedHistoryTabPending ? lastReceivedHistoryTab : nil
            receivedHistoryTabPending = false
            openHistoryProcess(historyProcess, tab: tab)
            return
        }
        if restoreEntryEditorIfNeeded() { return }
        rememberPreviousFrontmostApplication()
        refreshHistoryWindow()
        if settings.dynamicHistoryMode, receivedHistoryTabPending {
            historyWindow.showHistoryTab(lastReceivedHistoryTab)
            receivedHistoryTabPending = false
        }
		presentManagedWindow(historyWindow.window) {
			historyWindow.showWindow(nil)
		}
    }

    private func toggleHistoryFromHotkey() {
        if historyProcess != nil, remoteHistoryVisible {
            closeHistory(historyWindow)
            return
        }
        if historyWindow.isHistoryVisible {
            historyWindow.hide()
            return
        }
        showHistory(nil)
    }

	@objc private func toggleHistoryFromStatusMenu(_ sender: Any?) {
		toggleHistoryFromHotkey()
	}

    @objc private func showFileHistory(_ sender: Any?) {
        if let historyProcess {
            openHistoryProcess(historyProcess, tab: HistoryTabID.files)
            return
        }
        showHistory(sender)
        historyWindow.showFileHistory()
    }

    @objc private func showSecrets(_ sender: Any?) {
        let currentPassword = currentDatabasePassword(for: settings.databasePath)
        guard !currentPassword.isEmpty else {
            showInformationalAlert(
                title: "Clipman Secrets",
                message: "Secrets require a history password. Open Preferences, set a history password, and remember it in Keychain if you want secrets available after restart."
            )
            return
        }
        if historyProcess != nil {
            guard standaloneUnlock == nil else { return }
            let unlock = StandaloneUnlock()
            standaloneUnlock = unlock
            let response = unlock.run(
                title: "Unlock Clipman Secrets",
                message: "Enter the current history password to open Secrets.",
                fieldLabel: "Current history password"
            )
            standaloneUnlock = nil
            switch response {
            case .accepted(let password):
                guard password == currentPassword else {
                    _ = StandaloneUnlock().run(
                        title: "Clipman Secrets",
                        message: "The history password did not match. Secrets were not opened.",
                        fieldLabel: nil
                    )
                    return
                }
                remoteSecretsAuthorized = true
                if !presentInHistoryProcess(.secrets(secretSummaries())) {
                    remoteSecretsAuthorized = false
                }
            case .cancelled:
                break
            case .unavailable:
                showInformationalAlert(title: "Could Not Open Secrets", message: "Restart Clipman and try again.")
            }
            return
        }
        guard confirmSecretsPassword(currentPassword: currentPassword) else { return }
        if secretsWindow == nil {
            secretsWindow = SecretsWindowController(store: secretStore)
            secretsWindow?.secretsDelegate = self
        }
		presentManagedWindow(secretsWindow?.window) {
			secretsWindow?.showWindow(sender)
		}
    }

    private func confirmSecretsPassword(currentPassword: String) -> Bool {
        let alert = NSAlert()
        alert.messageText = "Unlock Clipman Secrets"
        alert.informativeText = "Enter the current history password to open Secrets."
        alert.addButton(withTitle: "Unlock")
        alert.addButton(withTitle: "Cancel")
        let field = NSSecureTextField(frame: NSRect(x: 0, y: 0, width: 360, height: 24))
        field.setAccessibilityLabel("Current history password")
        alert.accessoryView = field
        guard runModalWithTextEditingShortcuts(alert) == .alertFirstButtonReturn else { return false }
        if field.stringValue == currentPassword {
            return true
        }
        showInformationalAlert(title: "Clipman Secrets", message: "The history password did not match. Secrets were not opened.")
        return false
    }

    private func runModalWithTextEditingShortcuts(_ alert: NSAlert) -> NSApplication.ModalResponse {
        let monitor = NSEvent.addLocalMonitorForEvents(matching: .keyDown) { event in
            let modifiers = event.modifierFlags.intersection([.command, .option, .control, .shift])
            guard modifiers == [.command],
                  let command = event.charactersIgnoringModifiers?.lowercased() else {
                return event
            }
            switch command {
            case "a":
                NSApp.sendAction(#selector(NSText.selectAll(_:)), to: nil, from: nil)
                return nil
            case "x":
                NSApp.sendAction(#selector(NSText.cut(_:)), to: nil, from: nil)
                return nil
            case "c":
                NSApp.sendAction(#selector(NSText.copy(_:)), to: nil, from: nil)
                return nil
            case "v":
                NSApp.sendAction(#selector(NSText.paste(_:)), to: nil, from: nil)
                return nil
            default:
                return event
            }
        }
        defer {
            if let monitor {
                NSEvent.removeMonitor(monitor)
            }
        }
        return alert.runModal()
    }

    @objc private func toggleMonitoring(_ sender: Any?) {
        guard storageUnavailableReason.isEmpty else {
            retryStorage(sender)
            return
        }
        settings.monitoringEnabled.toggle()
        clipMergeDetector.reset()
        monitor.isEnabled = settings.monitoringEnabled
        try? settingsStore.save(settings)
        sounds.play(settings.monitoringEnabled ? .on : .off)
        updateStatusItem()
        rebuildMenu()
        refreshHistoryStatus()
    }

    private func quickPasteEntry(id: String) {
        guard let entry = store.entry(id: id) else {
            NSSound.beep()
            return
        }
        let mode = QuickPasteMode.normalize(settings.quickPasteModes[id])
        let text = TemplateResolver.resolveEntryText(entry)
        if mode != .copyOnly, !ensurePasteAutomationAccess() {
            return
        }
        switch mode {
        case .pasteRestore:
            monitor.writeTemporaryInternalText(
                text,
                richText: resolvedRichText(entry),
                imageFilename: embeddedImageFilename(for: entry),
                imageCapturedUnixMs: entry.CreatedUnixMs,
                restoreAfter: 0.35
            ) {
                self.sendPasteKeystroke()
            }
        case .pasteKeep:
            monitor.writeInternalText(
                text,
                richText: resolvedRichText(entry),
                imageFilename: embeddedImageFilename(for: entry),
                imageCapturedUnixMs: entry.CreatedUnixMs
            )
            sendPasteKeystroke()
        case .copyOnly:
            monitor.writeInternalText(
                text,
                richText: resolvedRichText(entry),
                imageFilename: embeddedImageFilename(for: entry),
                imageCapturedUnixMs: entry.CreatedUnixMs
            )
        }
        sounds.play(.copy)
        store.markUsed(entry.Id)
    }

    private func quickPasteSecret(id: String) {
        guard let secret = secretStore.entry(id: id) else {
            NSSound.beep()
            return
        }
        quickPaste(secret: secret)
    }

    private func quickPaste(secret: SecretEntry, target: pid_t? = nil) {
        guard !secret.Value.isEmpty else {
            NSSound.beep()
            return
        }
        guard ensurePasteAutomationAccess() else { return }
        monitor.writeTemporaryInternalText(secret.Value, restoreAfter: 0.35) {
            self.sendPasteKeystroke(to: target)
        }
        sounds.play(.copy)
    }

    @discardableResult
    private func sendPasteKeystroke(to processIdentifier: pid_t? = nil) -> Bool {
        guard CGPreflightPostEventAccess() else {
            lastPasteTargetInspection = "Blocked: Accessibility permission is unavailable"
            sounds.play(.skip)
            return false
        }
        guard let targetProcessIdentifier = processIdentifier ?? NSWorkspace.shared.frontmostApplication?.processIdentifier,
              targetProcessIdentifier != NSRunningApplication.current.processIdentifier
        else {
            lastPasteTargetInspection = "Blocked: no external destination application"
            sounds.play(.skip)
            return false
        }
        guard focusedElementAcceptsText(in: targetProcessIdentifier) else {
            sounds.play(.skip)
            return false
        }

        let source = CGEventSource(stateID: .hidSystemState)
        let commandDown = CGEvent(keyboardEventSource: source, virtualKey: CGKeyCode(kVK_Command), keyDown: true)
        let pasteDown = CGEvent(keyboardEventSource: source, virtualKey: CGKeyCode(kVK_ANSI_V), keyDown: true)
        let pasteUp = CGEvent(keyboardEventSource: source, virtualKey: CGKeyCode(kVK_ANSI_V), keyDown: false)
        let commandUp = CGEvent(keyboardEventSource: source, virtualKey: CGKeyCode(kVK_Command), keyDown: false)
        commandDown?.flags = .maskCommand
        pasteDown?.flags = .maskCommand
        pasteUp?.flags = .maskCommand
        commandUp?.flags = []

        for event in [commandDown, pasteDown, pasteUp, commandUp].compactMap({ $0 }) {
            event.postToPid(targetProcessIdentifier)
        }
        return true
    }

    private func focusedElementAcceptsText(in processIdentifier: pid_t) -> Bool {
        let applicationElement = AXUIElementCreateApplication(processIdentifier)
        var focusedValue: CFTypeRef?
        let focusedResult = AXUIElementCopyAttributeValue(
            applicationElement,
            "AXFocusedUIElement" as CFString,
            &focusedValue
        )
        guard focusedResult == .success,
              let focusedValue,
              CFGetTypeID(focusedValue) == AXUIElementGetTypeID()
        else {
            lastPasteTargetInspection = "Blocked: destination has no accessible focused control"
            return false
        }
        let focusedElement = unsafeDowncast(focusedValue, to: AXUIElement.self)

        var enabledValue: CFTypeRef?
        if AXUIElementCopyAttributeValue(focusedElement, "AXEnabled" as CFString, &enabledValue) == .success,
           let enabled = enabledValue as? Bool,
           !enabled {
            lastPasteTargetInspection = "Blocked: focused control is disabled"
            return false
        }

        var roleValue: CFTypeRef?
        _ = AXUIElementCopyAttributeValue(focusedElement, "AXRole" as CFString, &roleValue)
        let role = roleValue as? String ?? "Unknown"

        var editableValue: CFTypeRef?
        if AXUIElementCopyAttributeValue(focusedElement, "AXEditable" as CFString, &editableValue) == .success,
           let editable = editableValue as? Bool,
           editable {
            lastPasteTargetInspection = "Allowed: focused role \(role) reports editable text"
            return true
        }

        let textRoles: Set<String> = ["AXTextField", "AXTextArea", "AXComboBox", "AXSearchField"]
        if textRoles.contains(role) {
            lastPasteTargetInspection = "Allowed: focused role \(role) accepts text"
            return true
        }

        for attribute in ["AXSelectedText", "AXSelectedTextRange"] {
            var settable = DarwinBoolean(false)
            if AXUIElementIsAttributeSettable(focusedElement, attribute as CFString, &settable) == .success,
               settable.boolValue {
                lastPasteTargetInspection = "Allowed: focused role \(role) exposes writable \(attribute)"
                return true
            }
        }

        lastPasteTargetInspection = "Blocked: focused role \(role) does not accept text"
        return false
    }

    private func ensurePasteAutomationAccess() -> Bool {
        if CGPreflightPostEventAccess() {
            return true
        }

        let options = ["AXTrustedCheckOptionPrompt": true] as CFDictionary
        _ = AXIsProcessTrustedWithOptions(options)
        _ = CGRequestPostEventAccess()
        return CGPreflightPostEventAccess()
    }

    @objc private func showContextHelp(_ sender: Any?) { ContextHelp.shared.show() }

    @objc private func openManual(_ sender: Any?) {
        let bundled = Bundle.main.resourceURL?.appendingPathComponent("Manual.html")
        if let bundled, FileManager.default.fileExists(atPath: bundled.path) {
            NSWorkspace.shared.open(bundled)
        } else {
            let alert = NSAlert()
            alert.messageText = "Clipman Manual Not Found"
            alert.informativeText = "Manual.html was not found in the app bundle."
            alert.runModal()
        }
    }

    private func formatDiagnosticTime(_ unixMs: Int64) -> String {
        guard unixMs > 0 else { return "Never" }
        let formatter = DateFormatter()
        formatter.dateFormat = "yyyy-MM-dd HH:mm:ss"
        return formatter.string(from: Date(timeIntervalSince1970: TimeInterval(unixMs) / 1000.0))
    }

    @objc private func checkForUpdates(_ sender: Any?) {
        runUpdateCheck(manual: true)
    }

    @objc private func openVersionHistory(_ sender: Any?) {
        updates.openVersionHistory()
    }

    @objc private func openProjectPage(_ sender: Any?) {
        if let url = URL(string: "https://github.com/OnjLouis/Clipman") {
            NSWorkspace.shared.open(url)
        }
    }

    @objc private func openContactPage(_ sender: Any?) {
        if let url = URL(string: "https://onj.me/contact") {
            NSWorkspace.shared.open(url)
        }
    }

    @objc private func openDonatePage(_ sender: Any?) {
        if let url = URL(string: "https://onj.me/donate") {
            NSWorkspace.shared.open(url)
        }
    }

    @objc private func showDiagnostics(_ sender: Any?) {
        let version = Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? "unknown"
        let build = Bundle.main.object(forInfoDictionaryKey: "CFBundleVersion") as? String ?? "unknown"
        let buildStamp = Bundle.main.object(forInfoDictionaryKey: "ClipmanBuildStampUtcMs") as? String ?? "unknown"
        let dataFolder = URL(fileURLWithPath: settings.databasePath).deletingLastPathComponent().path
        let serverStatus = store.serverSyncStatus()
        let textEntries = store.entries()
        let richEntries = textEntries.compactMap { RichTextData.normalize($0.RichText) }
        let richHTMLCount = richEntries.filter { !$0.HtmlFragment.isEmpty }.count
        let richRTFCount = richEntries.filter { !$0.RtfBase64.isEmpty }.count
        let richBytes = richEntries.reduce(0) { total, payload in
            total + payload.HtmlFragment.utf8.count + (Data(base64Encoded: payload.RtfBase64)?.count ?? 0)
        }
        let report = [
            "Clipman diagnostics",
            "",
            "Version: \(version)",
            "Build: \(build)",
            "Build stamp: \(buildStamp)",
            "Device: \(settings.deviceName)",
            "Monitoring: \(settings.monitoringEnabled ? "On" : "Off")",
            "Data folder: \(dataFolder)",
            "Storage mode: \(settings.storageMode)",
            "Server host: \(settings.serverUrl.isEmpty ? "not set" : settings.serverUrl)",
            "Server sync enabled: \(serverStatus.enabled)",
            "Server sync configured: \(serverStatus.configured)",
            "Server sync revision: \(serverStatus.revision.isEmpty ? "None" : serverStatus.revision)",
            "Server sync last poll: \(formatDiagnosticTime(serverStatus.lastPollUnixMs))",
            "Server sync last success: \(formatDiagnosticTime(serverStatus.lastSuccessUnixMs))",
            "Server sync last upload: \(formatDiagnosticTime(serverStatus.lastUploadUnixMs))",
            "Server sync next retry: \(formatDiagnosticTime(serverStatus.nextPollUnixMs))",
            "Server sync consecutive failures: \(serverStatus.consecutiveFailures)",
            "Text history: \(settings.databasePath)",
            "Local text cache: \(textHistoryURL(for: settings).path)",
            "Text entries: \(textEntries.count)",
            "Rich text history: \(settings.richTextHistoryEnabled ? "enabled" : "disabled")",
            "Rich text payloads: \(richEntries.count) entries (HTML \(richHTMLCount), RTF \(richRTFCount), \(richBytes) bytes)",
            "File history: \(fileHistoryURL(for: settings).path)",
            "File events: \(fileStore.eventCount())",
            "Secrets: \(secretStore.entries().count) configured",
            "Runtime crash log: \(RuntimeLogger.logURL.path)",
            "Text sort: \(settings.sortMode), \(settings.sortDescending ? "descending" : "ascending")",
            "File sort: \(settings.fileHistorySortMode), \(settings.fileHistorySortDescending ? "descending" : "ascending")",
            "Group filter: \(settings.groupFilter)",
            "Remember password: \(settings.rememberDatabasePassword ? "On" : "Off")",
            "Run at login: \(settings.runAtStartup ? "On" : "Off")",
            "Add clipboard item on startup: \(settings.captureClipboardOnStartup ? "On" : "Off")",
            "Save Universal Clipboard items to history: \(settings.captureUniversalClipboard ? "On" : "Off")",
            "Auto-copy latest remote text: \(settings.autoCopyLatestRemoteText ? "On" : "Off")",
            "Paste after Enter: \(settings.pasteAfterEnter ? "On" : "Off")",
            "Paste automation access: \(CGPreflightPostEventAccess() ? "Allowed" : "Not allowed")",
            "Last paste destination: \(lastPasteTargetInspection)",
            "Dynamic history mode: \(settings.dynamicHistoryMode ? "On" : "Off")",
            "Update checks: \(settings.updateCheckFrequency)",
            "Ignored applications: \(settings.ignoredApplications.isEmpty ? "None" : settings.ignoredApplications.joined(separator: ", "))",
            "",
            monitor.diagnosticsReport()
        ].joined(separator: "\n")

        let alert = NSAlert()
        alert.messageText = "Clipman Diagnostics"
        alert.addButton(withTitle: "Close")
        let textView = NSTextView(frame: NSRect(x: 0, y: 0, width: 620, height: 320))
        textView.string = report
        textView.isEditable = false
        textView.isSelectable = true
        textView.isRichText = false
        textView.font = .monospacedSystemFont(ofSize: NSFont.systemFontSize, weight: .regular)
        textView.setAccessibilityLabel("Clipman diagnostics report")
        let scroll = NSScrollView(frame: NSRect(x: 0, y: 0, width: 620, height: 320))
        scroll.borderType = .bezelBorder
        scroll.hasVerticalScroller = true
        scroll.documentView = textView
        alert.accessoryView = scroll
        alert.runModal()
    }

    @objc private func showPreferences(_ sender: Any?) {
        let databasePasswordAvailable = !currentDatabasePassword(for: settings.databasePath).isEmpty
        if historyProcess != nil {
            _ = presentInHistoryProcess(.preferences(PreferencesPresentation(
                payload: PreferencesPayload(settings), encrypted: encryptedHistoryExists(for: settings),
                rememberedPasswordExists: keychain.hasPassword(for: settings.databasePath),
                passwordAvailable: databasePasswordAvailable
            )))
            return
        }
        if preferencesWindow == nil {
            preferencesWindow = PreferencesWindowController(
                settings: settings,
                historyIsEncrypted: encryptedHistoryExists(for: settings),
                rememberedPasswordExists: keychain.hasPassword(for: settings.databasePath),
                databasePasswordAvailable: databasePasswordAvailable
            )
            preferencesWindow?.preferencesDelegate = self
        } else {
            preferencesWindow?.update(
                settings: settings,
                historyIsEncrypted: encryptedHistoryExists(for: settings),
                rememberedPasswordExists: keychain.hasPassword(for: settings.databasePath),
                databasePasswordAvailable: databasePasswordAvailable
            )
        }
		presentManagedWindow(preferencesWindow?.window) {
			preferencesWindow?.showWindow(nil)
			NSApp.activate(ignoringOtherApps: true)
		}
    }

    @objc private func openSettingsFolder(_ sender: Any?) {
        let folder = settingsStore.dataFolder(for: settings)
        try? FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        NSWorkspace.shared.open(folder)
    }

    @objc private func showAbout(_ sender: Any?) {
        let alert = NSAlert()
        alert.messageText = "Clipman"
        alert.informativeText = "Native macOS clipboard history for shared Clipman text databases."
        alert.runModal()
    }

    @objc private func quit(_ sender: Any?) {
        NSApp.terminate(nil)
    }

    @objc private func saveCurrentClipboard(_ sender: Any?) {
        monitor.saveCurrentContents()
    }

    func clipboardMonitor(_ monitor: ClipboardMonitor, didCapture text: String, richText: RichTextPayload?, sourceApplication: String, observedAtMilliseconds: Int64, changeIdentifier: Int, deliberate: Bool, startupCapture: Bool) {
        guard storageUnavailableReason.isEmpty else {
            clipMergeDetector.reset()
            sounds.play(.skip)
            return
        }
        if startupCapture && !store.entryID(forText: text).isEmpty {
            clipMergeDetector.reset()
            return
        }
        if !deliberate && store.hasRecentlyTouchedRemoteText(text, excluding: settings.deviceName) {
            return
        }
        if !deliberate && SensitiveDataExclusion.matchName(in: text, mode: settings.sensitiveDataMode, presetIds: settings.sensitiveDataPresetIds) != nil {
            clipMergeDetector.reset()
            sounds.play(.exclude)
            return
        }
        let capturedRichText = settings.richTextHistoryEnabled ? richText : nil
        let isEmbeddedImage = EmbeddedImageHTML.imageInfo(from: capturedRichText) != nil
        let observation = ClipMergeObservation(kind: .text, signature: text, sourceApplication: sourceApplication, changeIdentifier: changeIdentifier, values: [text])
        let decision = clipMergeDetector.observe(
            observation,
            nowMilliseconds: observedAtMilliseconds,
            enabled: settings.clipMergeEnabled,
            windowMilliseconds: settings.clipMergeWindowMilliseconds,
            deliberate: deliberate
        )
        if decision.suppressDuplicate {
            return
        }
        if decision.shouldMerge, let base = decision.base, let firstTap = decision.firstTap, let baseText = base.values.first {
            let mergedText = baseText + ClipMergeDetector.separator(mode: settings.clipMergeSeparatorMode, custom: settings.clipMergeCustomSeparator) + text
            store.mergeCapturedText(baseID: base.historyID, baseText: baseText, firstTapID: firstTap.historyID, firstTapText: text, mergedText: mergedText, group: sourceApplication) { [weak self] savedID in
                guard let self, let savedID else {
                    self?.sounds.play(.skip)
                    return
                }
                self.monitor.writeInternalText(mergedText, richText: nil)
                self.clipMergeDetector.completeMerge(
                    ClipMergeObservation(kind: .text, signature: mergedText, sourceApplication: sourceApplication, values: [mergedText]),
                    historyID: savedID
                )
                self.rememberReceivedHistoryTab(LinkClassifier.isLinkOnlyText(mergedText) ? HistoryTabID.links : HistoryTabID.text)
                self.sounds.play(.merge)
            }
            return
        }
        store.addTextWithResult(
            text,
            group: sourceApplication,
            richText: capturedRichText,
            maxEmbeddedImageBytes: isEmbeddedImage ? EmbeddedImageHTML.totalBudgetBytes : nil
        ) { [weak self] result in
            guard let self else { return }
            switch result {
            case .saved:
                self.clipMergeDetector.setCurrentHistoryID(self.store.entryID(forText: text), matching: text)
                self.rememberReceivedHistoryTab(capturedRichText != nil ? HistoryTabID.richText : LinkClassifier.isLinkOnlyText(text) ? HistoryTabID.links : HistoryTabID.text)
                self.sounds.play(.copy)
                if !deliberate {
                    self.queueAutomaticWebsiteTitle(entryID: self.store.entryID(forText: text), text: text)
                }
            case .refused(let reason):
                self.reportImageRefusal(reason, deliberate: deliberate)
            case .failed:
                if self.storageUnavailableReason.isEmpty {
                    self.sounds.play(.skip)
                }
            }
        }
    }

    func clipboardMonitor(_ monitor: ClipboardMonitor, didRejectImage reason: String, deliberate: Bool) {
        reportImageRefusal(reason, deliberate: deliberate)
    }

    private func reportImageRefusal(_ reason: String, deliberate: Bool) {
        sounds.play(.skip)
        RuntimeLogger.write("Clipboard image was not saved.", details: reason)
        if deliberate {
            showInformationalAlert(title: "Image Not Saved", message: reason)
            return
        }
        NSAccessibility.post(
            element: NSApplication.shared,
            notification: .announcementRequested,
            userInfo: [
                .announcement: "Clipman did not save the image. \(reason)",
                .priority: NSAccessibilityPriorityLevel.high.rawValue
            ]
        )
    }

    func clipboardMonitor(_ monitor: ClipboardMonitor, didCaptureFiles files: [String], formats: [String], containsText: Bool, sourceApplication: String, operation: String, observedAtMilliseconds: Int64, changeIdentifier: Int, deliberate: Bool, startupCapture: Bool) {
        guard storageUnavailableReason.isEmpty else {
            clipMergeDetector.reset()
            sounds.play(.skip)
            return
        }
        if startupCapture && !fileStore.eventID(files: files).isEmpty {
            clipMergeDetector.reset()
            return
        }
        let normalizedOperation = operation.isEmpty ? "Copy" : operation
        let signature = normalizedOperation.uppercased() + "\n" + files.map { $0.uppercased() }.sorted().joined(separator: "\n")
        let observation = ClipMergeObservation(kind: .files, signature: signature, sourceApplication: sourceApplication, operation: normalizedOperation, changeIdentifier: changeIdentifier, values: files)
        let decision = clipMergeDetector.observe(
            observation,
            nowMilliseconds: observedAtMilliseconds,
            enabled: settings.clipMergeEnabled,
            windowMilliseconds: settings.clipMergeWindowMilliseconds,
            deliberate: deliberate
        )
        if decision.suppressDuplicate {
            return
        }
        if decision.shouldMerge, let base = decision.base, let firstTap = decision.firstTap {
            if normalizedOperation.caseInsensitiveCompare("Move") == .orderedSame,
               (!ClipMergeFilePolicy.sourcesAreAvailable(base.values) || !ClipMergeFilePolicy.sourcesAreAvailable(files)) {
                clipMergeDetector.retainFirstTap(firstTap)
                return
            }
            var seen = Set<String>()
            let mergedFiles = (base.values + files).filter { seen.insert($0.lowercased()).inserted }
            fileStore.mergeCapturedEvents(baseID: base.historyID, baseFiles: base.values, firstTapID: firstTap.historyID, firstTapFiles: files, files: mergedFiles, formats: Array(Set(formats)).sorted(), containsText: true, source: sourceApplication, operation: normalizedOperation) { [weak self] savedID in
                guard let self, let savedID else {
                    self?.sounds.play(.skip)
                    return
                }
                self.monitor.writeInternalFiles(mergedFiles, includeText: true)
                let mergedSignature = normalizedOperation.uppercased() + "\n" + mergedFiles.map { $0.uppercased() }.sorted().joined(separator: "\n")
                self.clipMergeDetector.completeMerge(
                    ClipMergeObservation(kind: .files, signature: mergedSignature, sourceApplication: sourceApplication, operation: normalizedOperation, values: mergedFiles),
                    historyID: savedID
                )
                self.rememberReceivedHistoryTab(HistoryTabID.files)
                self.sounds.play(.merge)
            }
            return
        }
        fileStore.add(files: files, formats: formats, containsText: containsText, source: sourceApplication, operation: normalizedOperation) { [weak self] saved in
            guard let self else { return }
            if saved {
                self.clipMergeDetector.setCurrentHistoryID(self.fileStore.eventID(files: files), matching: signature)
                self.rememberReceivedHistoryTab(HistoryTabID.files)
                self.sounds.play(.copy)
            } else if self.storageUnavailableReason.isEmpty {
                self.sounds.play(.skip)
            }
        }
    }

    func clipboardMonitor(_ monitor: ClipboardMonitor, didCaptureAdditionalImage text: String, richText: RichTextPayload, sourceApplication: String, startupCapture: Bool) {
        guard storageUnavailableReason.isEmpty else { return }
        if startupCapture && !store.entryID(forText: text).isEmpty { return }
        store.addTextWithResult(
            text,
            group: sourceApplication,
            richText: richText,
            maxEmbeddedImageBytes: EmbeddedImageHTML.totalBudgetBytes
        ) { result in
            if case .refused(let reason) = result {
                RuntimeLogger.write("Copied image file was kept in File History but not added to Rich Text history.", details: reason)
            }
        }
    }

    func clipboardMonitorDidSkipIgnoredApplication(_ monitor: ClipboardMonitor) {
        clipMergeDetector.reset()
        sounds.play(.skip)
    }

    func clipboardMonitorDidWriteInternalClipboard(_ monitor: ClipboardMonitor) {
        clipMergeDetector.reset()
    }

    private func rememberReceivedHistoryTab(_ tabID: String) {
        guard settings.dynamicHistoryMode else { return }
        lastReceivedHistoryTab = tabID
        receivedHistoryTabPending = true
    }

    func clipStoreDidChange() {
        if !initialTextHistoryResultLogged {
            initialTextHistoryResultLogged = true
            RuntimeLogger.debug("Initial text history result reached the main thread.", details: "entryCount=\(store.entryCount())")
        }
        databaseErrorAlertShown = false
        clearStorageFailureIfNeeded(area: "text history")
        refreshTextEntries()
        copyLatestRemoteTextIfNeeded()
    }

    func clipStoreServerSyncDidRecover() {
        clearServerSyncWarningIfNeeded()
    }

    func clipStoreDidWriteThrough(channelNames: [String]) {
        guard !channelNames.isEmpty else { return }
        for name in channelNames {
            let message = "Added to \(name) for your other devices."
            RuntimeLogger.write("Clipman wrote an entry through to an unsubscribed sync channel.", details: message)
            NSAccessibility.post(
                element: NSApplication.shared,
                notification: .announcementRequested,
                userInfo: [
                    .announcement: message,
                    .priority: NSAccessibilityPriorityLevel.high.rawValue
                ]
            )
        }
    }

    func fileHistoryStoreDidChange() {
        if !initialFileHistoryResultLogged {
            initialFileHistoryResultLogged = true
            RuntimeLogger.debug("Initial file history result reached the main thread.", details: "eventCount=\(fileStore.events().count)")
        }
        clearStorageFailureIfNeeded(area: "file history")
        refreshFileEvents()
    }

    func fileHistoryStoreDidFail(error: Error) {
        RuntimeLogger.debug("File history load or save failed.", details: "errorType=\(String(describing: type(of: error)))")
        RuntimeLogger.write("File history store failed.", error: error, details: "Area: file history")
        if isDatabasePasswordError(error) {
            recoverHistoryPassword(after: error, area: "file history")
            return
        }
        handleStorageFailure(error: error, area: "file history")
    }

    func clipStoreNeedsPassword(for path: String) -> String? {
        RuntimeLogger.debug("Text history requested a password.")
        let identityPath = databasePasswordIdentityPath(for: path)
        if let password = sessionPassword(for: identityPath), !password.isEmpty {
            RuntimeLogger.debug("A session password was available for text history.")
            return password
        }
        guard !cancelledPasswordPaths.contains(identityPath) else {
            RuntimeLogger.debug("Password prompting was skipped because it was already cancelled for this history.")
            return nil
        }
        guard let password = promptForDatabasePassword(path: identityPath) else {
            cancelledPasswordPaths.insert(identityPath)
            RuntimeLogger.debug("History password prompt was cancelled or left empty.")
            return nil
        }
        RuntimeLogger.debug("History password prompt returned a non-empty value.")
        applyDatabasePassword(password, for: identityPath)
        return password
    }

    private func promptForDatabasePassword(path: String) -> String? {
        RuntimeLogger.debug("Presenting history password prompt.")
        if openManagedWindowIDs.isEmpty, standaloneUnlock == nil {
            let unlock = StandaloneUnlock()
            standaloneUnlock = unlock
            let response = unlock.run(
                title: "History Password Required",
                message: "Enter the password for \(path).",
                fieldLabel: "History password"
            )
            standaloneUnlock = nil
            switch response {
            case .accepted(let password): return password.isEmpty ? nil : password
            case .cancelled: return nil
            case .unavailable: break
            }
        }
        let alert = NSAlert()
        alert.messageText = "History Password Required"
        alert.informativeText = "Enter the password for \(path)."
        alert.addButton(withTitle: "Unlock")
        alert.addButton(withTitle: "Cancel")
        let field = NSSecureTextField(frame: NSRect(x: 0, y: 0, width: 360, height: 24))
        field.setAccessibilityLabel("History password")
        alert.accessoryView = field
        let result = alert.runModal()
        guard result == .alertFirstButtonReturn else {
            RuntimeLogger.debug("History password prompt was dismissed without Unlock.")
            return nil
        }
        let password = field.stringValue
        RuntimeLogger.debug("Unlock was pressed in the history password prompt.", details: "valueIsEmpty=\(password.isEmpty)")
        return password.isEmpty ? nil : password
    }

    func clipStoreDidFail(error: Error) {
        RuntimeLogger.debug("Text history load or save failed.", details: "errorType=\(String(describing: type(of: error)))")
        RuntimeLogger.write("Text history store failed.", error: error, details: "Area: text history")
        if isDatabasePasswordError(error) {
            recoverHistoryPassword(after: error, area: "text history")
            return
        }
        if isServerSyncError(error) {
            handleServerSyncFailure(error)
            return
        }
        if isRecoverableStorageError(error) {
            handleStorageFailure(error: error, area: "text history")
            return
        }
        guard !databaseErrorAlertShown else { return }
        databaseErrorAlertShown = true
        let alert = NSAlert(error: error)
        alert.messageText = "Clipman Database Error"
        alert.runModal()
    }

    @objc private func retryStorage(_ sender: Any?) {
        seedServerCacheFromConfiguredDatabase()
        let password = currentDatabasePassword(for: settings.databasePath)
        store.setDatabaseURL(textHistoryURL(for: settings), password: password)
        configureTextHistoryServerStorage()
        store.load()
        fileStore.load()
    }

    private func handleStorageFailure(error: Error, area: String) {
        guard isRecoverableStorageError(error) else {
            let alert = NSAlert(error: error)
            alert.messageText = area == "file history" ? "Clipman File History Error" : "Clipman Database Error"
            alert.runModal()
            return
        }

        markStorageUnavailable(area: area, message: "\(area) storage is unavailable: \(error.localizedDescription)")
    }

    private func markStorageUnavailable(area: String, message: String) {
        let wasAvailable = storageUnavailableReason.isEmpty
        storageUnavailableReasons[area] = message
        if settings.monitoringEnabled && monitor.isEnabled {
            monitor.isEnabled = false
            monitoringPausedForStorage = true
        }
        updateStatusItem()
        rebuildMenu()
        refreshHistoryStatus()
        if wasAvailable {
            sounds.play(.skip)
        }
    }

    private func handleServerSyncFailure(_ error: Error) {
        let message = "Server sync is unavailable: \(error.localizedDescription)"
        serverSyncWarning = message
        updateStatusItem()
        rebuildMenu()
        refreshHistoryStatus()
        // Background connectivity failures are status information, not skipped clipboard actions.
    }

    @objc private func showQuickClip(_ sender: Any?) {
        if let historyProcess {
            openHistoryProcess(historyProcess, quickClip: true)
            return
        }
        if historyWindow.hasEntryEditor {
            if historyWindow.isEntryEditorFocused { historyWindow.hide() }
            else { _ = restoreEntryEditorIfNeeded() }
            return
        }
        let historyWasVisible = historyWindow.isHistoryVisible
        showHistory(sender)
        defer { if !historyWasVisible { historyWindow.hide() } }
        historyWindow.showQuickClip()
    }

    private func restoreEntryEditorIfNeeded() -> Bool {
        guard historyWindow.hasEntryEditor else { return false }
        presentManagedWindow(historyWindow.window) {
            historyWindow.restoreEntryEditor()
        }
        return true
    }

    private func clearServerSyncWarningIfNeeded() {
        guard !serverSyncWarning.isEmpty else { return }
        serverSyncWarning = ""
        updateStatusItem()
        rebuildMenu()
        refreshHistoryStatus()
    }

    private func recoverHistoryPassword(after _: Error, area: String) {
        guard !databasePasswordRecoveryInProgress else { return }
        databasePasswordRecoveryInProgress = true
        defer { databasePasswordRecoveryInProgress = false }

        let identityPath = databasePasswordIdentityPath(for: settings.databasePath)
        sessionDatabasePassword = ""
        sessionPasswordDatabasePath = ""
        guard let password = promptForDatabasePassword(path: identityPath) else {
            cancelledPasswordPaths.insert(identityPath)
            markStorageUnavailable(area: area, message: "\(area) is locked because the history password was not supplied.")
            return
        }

        applyDatabasePassword(password, for: identityPath)
        databaseErrorAlertShown = false
        clearStorageFailureIfNeeded(area: area)
        store.setDatabaseURL(textHistoryURL(for: settings), password: password)
        configureTextHistoryServerStorage()
        store.load()
        fileStore.load()
    }

    private func clearStorageFailureIfNeeded(area: String) {
        guard !storageUnavailableReason.isEmpty else { return }
        storageUnavailableReasons.removeValue(forKey: area)
        guard storageUnavailableReason.isEmpty else {
            updateStatusItem()
            rebuildMenu()
            refreshHistoryStatus()
            return
        }
        updateStatusItem()
        if monitoringPausedForStorage {
            monitoringPausedForStorage = false
            monitor.isEnabled = settings.monitoringEnabled
        }
        rebuildMenu()
        refreshHistoryStatus()
    }

    private func historySteadyStatusText() -> String {
        let monitoring = settings.monitoringEnabled ? "" : "Monitoring off. "
        if !storageUnavailableReason.isEmpty {
            return monitoring + "Storage unavailable."
        }
        if isServerStorageEnabled(settings) {
            if settings.serverToken.isEmpty {
                return monitoring + "Server token is missing. Import the server connection file in Preferences."
            }
            let status = store.serverSyncStatus()
            if !serverSyncWarning.isEmpty || status.consecutiveFailures > 0 {
                return monitoring + "Server unavailable; using local cache."
            }
            if !status.configured {
                return monitoring + "Server is not configured; using local cache."
            }
            if status.lastSuccessUnixMs <= 0 {
                return monitoring + "Connecting to Clipman Server."
            }
            return settings.monitoringEnabled ? "Ready. Server sync connected." : "Monitoring off. Server sync connected."
        }
        return settings.monitoringEnabled ? "Ready. Using local or shared-folder history." : "Monitoring off. Using local or shared-folder history."
    }

    private func isRecoverableStorageError(_ error: Error) -> Bool {
        if let databaseError = error as? ClipDatabaseError {
            switch databaseError {
            case .passwordRequired, .incorrectPassword:
                return false
            default:
                return true
            }
        }
        if error is ServerStorageError {
            return true
        }
        let nsError = error as NSError
        return nsError.domain == NSCocoaErrorDomain || nsError.domain == NSPOSIXErrorDomain
    }

    private func isServerSyncError(_ error: Error) -> Bool {
        if error is ServerSyncFailureError {
            return true
        }
        if error is ServerStorageError {
            return true
        }
        let nsError = error as NSError
        return nsError.domain == NSURLErrorDomain
    }

    private func isDatabasePasswordError(_ error: Error) -> Bool {
        guard let databaseError = error as? ClipDatabaseError else { return false }
        switch databaseError {
        case .passwordRequired, .incorrectPassword:
            return true
        default:
            return false
        }
    }

    func historyWindow(_ controller: HistoryWindowController, didChoose entry: ClipEntry) {
        pasteAfterHistoryHide = false
        copyAndCloseHistory(entry, controller: controller)
    }

    func historyWindow(_ controller: HistoryWindowController, didChooseUsingEnter entry: ClipEntry) {
        if settings.pasteAfterEnter, !ensurePasteAutomationAccess() {
            pasteAfterHistoryHide = false
            return
        }
        pasteAfterHistoryHide = settings.pasteAfterEnter
        copyAndCloseHistory(entry, controller: controller)
    }

    private func copyAndCloseHistory(_ entry: ClipEntry, controller: HistoryWindowController) {
        monitor.writeInternalText(
            TemplateResolver.resolveEntryText(entry),
            richText: resolvedRichText(entry),
            imageFilename: embeddedImageFilename(for: entry),
            imageCapturedUnixMs: entry.CreatedUnixMs
        )
        sounds.play(.copy)
        store.markUsed(entry.Id)
        closeHistory(controller)
    }

    func historyWindow(_ controller: HistoryWindowController, didTogglePin entry: ClipEntry) {
        store.togglePinned(entry.Id)
    }

    func historyWindow(_ controller: HistoryWindowController, didDelete entry: ClipEntry) {
        store.delete(entry.Id)
    }

    func historyWindow(_ controller: HistoryWindowController, didEdit entry: ClipEntry, name: String, text: String) {
        store.setNameAndText(id: entry.Id, name: name, text: text)
    }

    func historyWindow(_ controller: HistoryWindowController, didUpdateProperties entry: ClipEntry, name: String, group: String, text: String, isTemplate: Bool, useQuickCopy: Bool, quickCopyHotkey: HotkeyDescriptor?, quickPasteMode: QuickPasteMode) {
        store.setNameAndText(id: entry.Id, name: name, text: text)
        store.setGroup(ids: [entry.Id], group: group)
        store.setTemplate(id: entry.Id, isTemplate: isTemplate)
        if useQuickCopy {
            if let quickCopyHotkey {
                settings.quickCopyHotkeys[entry.Id] = quickCopyHotkey
                settings.quickPasteModes[entry.Id] = quickPasteMode.rawValue
            }
        } else {
            settings.quickCopyHotkeys.removeValue(forKey: entry.Id)
            settings.quickPasteModes.removeValue(forKey: entry.Id)
        }
        try? settingsStore.save(settings)
        configureHistoryQuickCopyState()
        registerHotkeys()
        sounds.play(.copy)
    }

    func historyWindow(_ controller: HistoryWindowController, didCopy entries: [ClipEntry]) {
        let text = entries.map(TemplateResolver.resolveEntryText).joined(separator: selectedEntriesSeparator())
        monitor.writeInternalText(
            text,
            richText: entries.count == 1 ? resolvedRichText(entries[0]) : nil,
            imageFilename: entries.count == 1 ? embeddedImageFilename(for: entries[0]) : nil,
            imageCapturedUnixMs: entries.count == 1 ? entries[0].CreatedUnixMs : nil
        )
        sounds.play(.copy)
    }

    func historyWindow(_ controller: HistoryWindowController, didCopyTextSelection text: String) -> Bool {
        guard monitor.writeInternalText(text) else { return false }
        sounds.play(.copy)
        return true
    }

    func historyWindow(_ controller: HistoryWindowController, didCopyNameAndContent entries: [ClipEntry]) {
        guard !entries.isEmpty else { return }
        if settings.pasteAfterEnter, !ensurePasteAutomationAccess() {
            pasteAfterHistoryHide = false
            return
        }
        let text = entries.map { entry in
            let content = TemplateResolver.resolveEntryText(entry)
            let name = entry.Name.trimmingCharacters(in: .whitespacesAndNewlines)
            return name.isEmpty ? content : name + "\n" + content
        }.joined(separator: selectedEntriesSeparator())
        guard monitor.writeInternalText(text) else {
            sounds.play(.skip)
            reportHistoryStatus(on: controller, "Could not copy the selected name and content.")
            return
        }
        for entry in entries {
            store.markUsed(entry.Id)
        }
        sounds.play(.copy)
        pasteAfterHistoryHide = settings.pasteAfterEnter
        closeHistory(controller)
    }

    func historyWindow(_ controller: HistoryWindowController, didCut entries: [ClipEntry]) {
        historyWindow(controller, didCopy: entries)
        for entry in entries where !entry.Pinned {
            store.delete(entry.Id)
        }
    }

    func historyWindow(_ controller: HistoryWindowController, didPushToOtherMachines entries: [ClipEntry]) {
        store.pushEntriesToOtherMachines(ids: entries.map(\.Id))
        sounds.play(.copy)
    }

    func historyWindow(_ controller: HistoryWindowController, didMove entries: [ClipEntry], direction: Int) {
        guard let first = entries.first else { return }
        moveHistoryEntries(entries, direction: direction, visibleIDs: controller.visibleEntryIDsForMove(pinned: first.Pinned))
    }

    private func moveHistoryEntries(_ entries: [ClipEntry], direction: Int, visibleIDs: [String]) {
        guard !entries.isEmpty else { return }
        settings.sortMode = "Manual"
        settings.sortDescending = false
        try? settingsStore.save(settings)
        historyWindow.configureSort(
            textSortMode: settings.sortMode,
            textDescending: settings.sortDescending,
            fileSortMode: settings.fileHistorySortMode,
            fileDescending: settings.fileHistorySortDescending,
            selectedTab: settings.lastSelectedTab,
            selectedHistoryTab: settings.lastSelectedHistoryTab,
            historyTabOrder: settings.historyTabOrder,
            linksHistoryEnabled: settings.linksHistoryEnabled,
            richTextHistoryEnabled: settings.richTextHistoryEnabled,
            groupFilter: settings.groupFilter
        )
        store.moveEntries(
            ids: entries.map(\.Id),
            direction: direction,
            visibleIDs: visibleIDs
        )
    }

    func historyWindowDidRequestPaste(_ controller: HistoryWindowController, after entry: ClipEntry?) {
        pasteIntoHistory(controller, after: entry, richText: controller.isShowingRichTextHistory)
    }

    private func pasteIntoHistory(_ controller: HistoryWindowController, after entry: ClipEntry?, richText: Bool) {
        if richText,
           let fileURLs = RichTextData.localFileURLs(from: NSPasteboard.general) {
            guard settings.richTextHistoryEnabled, settings.includeImagesInRichTextHistory else {
                reportExplicitImagePasteFailure(
                    "Enable Rich Text history and Include images in Rich Text history before pasting an image file.",
                    in: controller
                )
                return
            }
            guard storageUnavailableReason.isEmpty else {
                reportExplicitImagePasteFailure("Clipman storage is currently unavailable.", in: controller)
                return
            }
            Task { @MainActor [weak self, weak controller] in
                guard let self, let controller else { return }
                do {
                    let prepared = try await Task.detached(priority: .utility) {
                        try EmbeddedImageFileImport.prepare(urls: fileURLs)
                    }.value
                    let pastedEntry = ClipEntry(
                        Text: prepared.text,
                        SourceMachine: self.settings.deviceName,
                        RichText: prepared.payload
                    )
                    self.store.insertTextsAfterSelected(
                        [pastedEntry],
                        afterID: entry?.Id,
                        maxEmbeddedImageBytes: EmbeddedImageHTML.totalBudgetBytes
                    ) { [weak self, weak controller] result in
                        guard let self, let controller else { return }
                        switch result {
                        case .saved:
                            self.reportHistoryStatus(on: controller, "Added image to Rich Text history after the selected entry.")
                            self.sounds.play(.copy)
                        case .refused(let reason):
                            self.reportExplicitImagePasteFailure(reason, in: controller)
                        case .failed:
                            self.reportExplicitImagePasteFailure("The image could not be saved to Clipman history.", in: controller)
                        }
                    }
                } catch {
                    self.reportExplicitImagePasteFailure(error.localizedDescription, in: controller)
                }
            }
            return
        }
        guard let text = PasteboardLinkText.read(from: .general), !text.isEmpty else {
            NSSound.beep()
            return
        }
        let pasted = text
            .components(separatedBy: "\n---\n")
            .map { $0.trimmingCharacters(in: .whitespacesAndNewlines) }
            .filter { !$0.isEmpty }
            .map { ClipEntry(Text: $0, SourceMachine: settings.deviceName) }
        store.insertTextsAfterSelected(pasted, afterID: entry?.Id)
    }

    private func reportExplicitImagePasteFailure(_ reason: String, in controller: HistoryWindowController) {
        reportHistoryStatus(on: controller, "Image not added: \(reason)")
        sounds.play(.skip)
        RuntimeLogger.write("Explicit Rich Text image-file paste was refused.", details: reason)
    }

    func historyWindowDidRequestSaveCurrentClipboard(_ controller: HistoryWindowController) {
        saveCurrentClipboard(nil)
    }

    func historyWindowDidRequestImport(_ controller: HistoryWindowController) {
        let panel = NSOpenPanel()
        panel.title = "Import Clipboard Entries"
        panel.prompt = "Import"
        panel.allowsMultipleSelection = false
        panel.canChooseDirectories = false
        panel.canChooseFiles = true
        panel.allowedContentTypes = supportedImportExportTypes()
        guard panel.runModal() == .OK, let url = panel.url else { return }
        importEntries(from: url, importPassword: nil)
    }

    private func importEntries(from url: URL, importPassword: String?) {
        store.importEntries(from: url, importPassword: importPassword) { [weak self] result in
            Task { @MainActor in
                switch result {
                case .success(let count):
                    self?.showInformationalAlert(
                        title: "Import Complete",
                        message: count == 1 ? "Imported one clipboard entry." : "Imported \(count) clipboard entries."
                    )
                case .failure(let error):
                    guard self?.isImportPasswordError(error) == true else { return }
                    guard let password = self?.promptForImportPassword(path: url.path) else { return }
                    self?.importEntries(from: url, importPassword: password)
                }
            }
        }
    }

    private func promptForImportPassword(path: String) -> String? {
        let alert = NSAlert()
        alert.messageText = "Import Password Required"
        alert.informativeText = "The selected Clipman import file is encrypted. Enter its history password."
        alert.addButton(withTitle: "Import")
        alert.addButton(withTitle: "Cancel")
        let field = NSSecureTextField(frame: NSRect(x: 0, y: 0, width: 360, height: 24))
        field.setAccessibilityLabel("Import file history password")
        alert.accessoryView = field
        let result = alert.runModal()
        guard result == .alertFirstButtonReturn else { return nil }
        let password = field.stringValue
        return password.isEmpty ? nil : password
    }

    private func isImportPasswordError(_ error: Error) -> Bool {
        guard let databaseError = error as? ClipDatabaseError else { return false }
        switch databaseError {
        case .passwordRequired, .incorrectPassword:
            return true
        default:
            return false
        }
    }

    func historyWindowDidRequestExport(_ controller: HistoryWindowController) {
        let panel = NSSavePanel()
        panel.title = "Export Clipboard Entries"
        panel.prompt = "Export"
        panel.nameFieldStringValue = "clipman-export"
        panel.allowedContentTypes = supportedImportExportTypes()
        guard panel.runModal() == .OK, let selectedURL = panel.url else { return }
        let url = removingDuplicatePathExtension(from: selectedURL)
        guard let passwordChoice = chooseExportPassword(for: url) else { return }
        let exportPassword: String?
        switch passwordChoice {
        case .current:
            exportPassword = nil
        case .password(let password):
            exportPassword = password
        case .none:
            exportPassword = ""
        }
        store.exportDatabase(to: url, exportPassword: exportPassword) { [weak self] result in
            Task { @MainActor in
                switch result {
                case .success:
                    self?.showInformationalAlert(title: "Export Complete", message: "Exported clipboard entries.")
                case .failure:
                    break
                }
            }
        }
    }

    private func removingDuplicatePathExtension(from url: URL) -> URL {
        let fileName = url.lastPathComponent
        let pathExtension = url.pathExtension
        guard !pathExtension.isEmpty else { return url }
        let duplicatedSuffix = ".\(pathExtension).\(pathExtension)"
        guard fileName.lowercased().hasSuffix(duplicatedSuffix.lowercased()) else { return url }
        return url.deletingPathExtension()
    }

    private func chooseExportPassword(for url: URL) -> ExportPasswordChoice? {
        guard url.pathExtension.caseInsensitiveCompare("clipdb") == .orderedSame else {
            return ExportPasswordChoice.none
        }

        while true {
            let currentPasswordAvailable = !store.currentPassword().isEmpty
            let alert = NSAlert()
            alert.messageText = "Export Password"
            alert.informativeText = "Choose how to protect this .clipdb export."
            alert.addButton(withTitle: "Continue")
            alert.addButton(withTitle: "Cancel")

            let popup = NSPopUpButton(frame: NSRect(x: 0, y: 0, width: 360, height: 26), pullsDown: false)
            if currentPasswordAvailable {
                popup.addItem(withTitle: "Use current history password")
            }
            popup.addItem(withTitle: "Use a new export password")
            popup.addItem(withTitle: "Use no password")
            popup.setAccessibilityLabel("Export password choice")
            alert.accessoryView = popup

            guard alert.runModal() == .alertFirstButtonReturn else { return nil }

            let selection = popup.titleOfSelectedItem ?? ""
            if selection == "Use current history password" {
                guard confirmCurrentExportPassword() else { continue }
                return .current
            }
            if selection == "Use no password" {
                if currentPasswordAvailable {
                    guard confirmCurrentExportPassword() else { continue }
                }
                return ExportPasswordChoice.none
            }
            guard let password = promptForNewExportPassword() else { continue }
            if currentPasswordAvailable {
                guard confirmCurrentExportPassword() else { continue }
            }
            return .password(password)
        }
    }

    private func confirmCurrentExportPassword() -> Bool {
        let alert = NSAlert()
        alert.messageText = "Confirm History Password"
        alert.informativeText = "Enter the current history password to create this export."
        alert.addButton(withTitle: "Export")
        alert.addButton(withTitle: "Cancel")
        let field = NSSecureTextField(frame: NSRect(x: 0, y: 0, width: 360, height: 24))
        field.setAccessibilityLabel("Current history password")
        alert.accessoryView = field
        guard alert.runModal() == .alertFirstButtonReturn else { return false }
        if field.stringValue == store.currentPassword() {
            return true
        }
        showInformationalAlert(title: "Export Password", message: "The current history password did not match. The export was not created.")
        return false
    }

    private func promptForNewExportPassword() -> String? {
        let alert = NSAlert()
        alert.messageText = "New Export Password"
        alert.informativeText = "Enter and confirm the password for this export file."
        alert.addButton(withTitle: "Export")
        alert.addButton(withTitle: "Cancel")

        let passwordField = NSSecureTextField(frame: NSRect(x: 0, y: 0, width: 360, height: 24))
        passwordField.placeholderString = "New export password"
        passwordField.setAccessibilityLabel("New export password")
        let confirmField = NSSecureTextField(frame: NSRect(x: 0, y: 0, width: 360, height: 24))
        confirmField.placeholderString = "Confirm new export password"
        confirmField.setAccessibilityLabel("Confirm new export password")
        let stack = NSStackView(views: [passwordField, confirmField])
        stack.orientation = .vertical
        stack.spacing = 8
        stack.frame = NSRect(x: 0, y: 0, width: 360, height: 56)
        alert.accessoryView = stack

        guard alert.runModal() == .alertFirstButtonReturn else { return nil }
        let password = passwordField.stringValue
        if password.isEmpty {
            showInformationalAlert(title: "Export Password", message: "Enter an export password, or choose Use no password.")
            return nil
        }
        if password != confirmField.stringValue {
            showInformationalAlert(title: "Export Password", message: "The export password and confirmation do not match.")
            return nil
        }
        return password
    }

    func historyWindow(_ controller: HistoryWindowController, didCleanURLTracking entries: [ClipEntry]) {
        transformSelectedEntries(entries, transform: URLTrackingCleaner.cleanText(_:))
    }

    func historyWindow(_ controller: HistoryWindowController, didRequestWebsiteTitleFor entry: ClipEntry) {
        guard let current = store.entry(id: entry.Id),
              current.Text == entry.Text,
              current.Name.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty,
              LinkClassifier.isLinkOnlyText(current.Text)
        else {
            NSSound.beep()
            return
        }
        let validatedURL: URL
        do {
            validatedURL = try LinkFetchSafety.validatedURL(current.Text, resolveHost: false, allowCapabilityURL: true)
        } catch {
            applyWebsiteTitleFallback(
                controller: controller,
                entryID: current.Id,
                expectedText: current.Text,
                failureReason: error.localizedDescription
            )
            return
        }
        guard !websiteTitleFetches.contains(current.Id) else {
            sounds.play(.skip)
            showInformationalAlert(title: "Website Title", message: "Clipman is already requesting a title for this link.")
            return
        }

        let host = validatedURL.host ?? "this website"
        if settings.confirmWebsiteTitleRequests {
            let alert = NSAlert()
            alert.messageText = "Contact Website for Its Title?"
            alert.informativeText = "Clipman will contact \(host) once to read the page title. The website can see that it was contacted. Clipman sends the selected link request, but no cookies, credentials or other clipboard content."
            alert.alertStyle = .warning
            alert.addButton(withTitle: "Cancel")
            alert.addButton(withTitle: "Use Website Title")
            let suppress = NSButton(checkboxWithTitle: "Do not show this again", target: nil, action: nil)
            suppress.setAccessibilityLabel("Do not show this again")
            suppress.setContextHelp("Turn this confirmation off. You can turn it back on in Preferences.")
            alert.accessoryView = suppress
            guard alert.runModal() == .alertSecondButtonReturn else { return }
            if suppress.state == .on {
                settings.confirmWebsiteTitleRequests = false
                try? settingsStore.save(settings)
            }
        }

        websiteTitleFetches.insert(current.Id)
        WebsiteTitleFetcher.fetch(urlText: current.Text, allowCapabilityURL: true) { [weak self] result in
            Task { @MainActor [weak self] in
                guard let self else { return }
                self.websiteTitleFetches.remove(current.Id)
                switch result {
                case .failure(let error):
                    self.applyWebsiteTitleFallback(
                        controller: controller,
                        entryID: current.Id,
                        expectedText: current.Text,
                        failureReason: error.localizedDescription
                    )
                case .success(let title):
                    guard let latest = self.store.entry(id: current.Id),
                          latest.Text == current.Text,
                          latest.Name.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
                    else {
                        self.sounds.play(.skip)
                        self.showInformationalAlert(title: "Website Title Not Applied", message: "The entry changed while Clipman was reading the website title, so its Name was left unchanged.")
                        return
                    }
                    self.store.setNameIfEmpty(id: latest.Id, expectedText: latest.Text, name: title) { [weak self] saved in
                        guard let self else { return }
                        if saved {
                            self.sounds.play(.copy)
                        } else {
                            self.sounds.play(.skip)
                            self.showInformationalAlert(title: "Website Title Not Applied", message: "The entry changed before the title could be saved, so its Name was left unchanged.")
                        }
                    }
                }
            }
        }
    }

    private func applyWebsiteTitleFallback(
        controller: HistoryWindowController,
        entryID: String,
        expectedText: String,
        failureReason: String
    ) {
        guard let fallbackName = LinkPresentation.make(urlText: expectedText)?.label,
              !fallbackName.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else {
            sounds.play(.skip)
            reportHistoryStatus(on: controller, failureReason)
            return
        }
        store.setNameIfEmpty(id: entryID, expectedText: expectedText, name: fallbackName) { [weak self, weak controller] saved in
            guard let self, let controller else { return }
            if saved {
                self.sounds.play(.copy)
                reportHistoryStatus(on: controller, "Website title unavailable; used \(fallbackName) as the link name.")
            } else {
                self.sounds.play(.skip)
                reportHistoryStatus(on: controller, "The link changed before its address label could be saved as the name.")
            }
        }
    }

    private func queueAutomaticWebsiteTitle(entryID: String, text: String) {
        guard settings.autoNameCopiedWebsiteLinks,
              !entryID.isEmpty,
              let entry = store.entry(id: entryID),
              entry.Name.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty,
              entry.Text == text,
              LinkClassifier.isLinkOnlyText(text),
              !websiteTitleFetches.contains(entryID),
              automaticWebsiteTitleQueue.count < 8,
              let validated = try? LinkFetchSafety.validatedURL(text, resolveHost: false)
        else { return }
        websiteTitleFetches.insert(entryID)
        automaticWebsiteTitleQueue.append((entryID, text, validated.host ?? "this website"))
        processNextAutomaticWebsiteTitle()
    }

    private func processNextAutomaticWebsiteTitle() {
        guard !automaticWebsiteTitleFetchRunning, !automaticWebsiteTitleQueue.isEmpty else { return }
        let request = automaticWebsiteTitleQueue.removeFirst()
        guard settings.autoNameCopiedWebsiteLinks else {
            websiteTitleFetches.remove(request.id)
            processNextAutomaticWebsiteTitle()
            return
        }
        automaticWebsiteTitleFetchRunning = true
        WebsiteTitleFetcher.fetch(urlText: request.text) { [weak self] result in
            Task { @MainActor [weak self] in
                guard let self else { return }
                switch result {
                case .failure(let error):
                    RuntimeLogger.write("Automatic website title lookup failed.", error: error, details: "Host: \(request.host)")
                    self.finishAutomaticWebsiteTitle(request.id)
                case .success(let title):
                    guard self.settings.autoNameCopiedWebsiteLinks,
                          let latest = self.store.entry(id: request.id),
                          latest.Text == request.text,
                          latest.Name.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
                    else {
                        self.finishAutomaticWebsiteTitle(request.id)
                        return
                    }
                    self.store.setNameIfEmpty(id: request.id, expectedText: request.text, name: title) { [weak self] saved in
                        guard let self else { return }
                        if !saved {
                            RuntimeLogger.write("Automatic website title was not applied because the entry changed.")
                        }
                        self.finishAutomaticWebsiteTitle(request.id)
                    }
                }
            }
        }
    }

    private func finishAutomaticWebsiteTitle(_ entryID: String) {
        websiteTitleFetches.remove(entryID)
        automaticWebsiteTitleFetchRunning = false
        processNextAutomaticWebsiteTitle()
    }

    func historyWindow(_ controller: HistoryWindowController, didCleanLinksForSharing entries: [ClipEntry]) {
        transformSelectedEntries(entries, transform: URLTrackingCleaner.cleanForSharing(_:))
    }

    func historyWindow(_ controller: HistoryWindowController, didNormalizeLineEndings entries: [ClipEntry], style: LineEndingStyle) {
        transformSelectedEntries(entries) { text in
            LineEndingNormalizer.normalize(text, to: style)
        }
    }

    func historyWindow(_ controller: HistoryWindowController, didSetGroup group: String, for entries: [ClipEntry]) {
        store.setGroup(ids: entries.map(\.Id), group: group)
    }

    func historyWindow(_ controller: HistoryWindowController, didChooseFileEvents events: [FileClipboardEvent]) {
        let paths = events.flatMap(\.Files)
        RuntimeLogger.debug("File-history restore requested.", details: "eventCount=\(events.count), fileCount=\(paths.count)")
        let existing: [String]
        do {
            existing = try FileRestoreAccess.readablePaths(paths)
            RuntimeLogger.debug("File-history read access checked.", details: "readableCount=\(existing.count)")
        } catch {
            RuntimeLogger.write("Could not access files selected for restoration.", error: error)
            sounds.play(.skip)
            showInformationalAlert(
                title: "Could Not Restore Files",
                message: "Clipman could not access the original files. Allow access if macOS asks. If access was denied, review Clipman under System Settings, Privacy & Security, Files and Folders.\n\n\(error.localizedDescription)"
            )
            return
        }
        guard !existing.isEmpty else {
            sounds.play(.skip)
            showInformationalAlert(title: "Could Not Restore Files", message: "The original files are no longer available at their recorded locations.")
            return
        }
        monitor.writeInternalFiles(existing)
        sounds.play(.copy)
        closeHistory(controller)
    }

    func historyWindow(_ controller: HistoryWindowController, didTogglePinFileEvent event: FileClipboardEvent) {
        fileStore.togglePinned(event.Id)
    }

    func historyWindow(_ controller: HistoryWindowController, didDeleteFileEvent event: FileClipboardEvent) {
        fileStore.delete(event.Id)
    }

    func historyWindow(_ controller: HistoryWindowController, didCopyFilePaths events: [FileClipboardEvent]) {
        let paths = events.flatMap(\.Files)
        guard !paths.isEmpty else {
            NSSound.beep()
            return
        }
        monitor.writeInternalText(paths.joined(separator: "\n"))
        sounds.play(.copy)
    }

    func historyWindow(_ controller: HistoryWindowController, didRequestGoToFileEvent event: FileClipboardEvent) {
        guard event.Files.count == 1,
              let path = event.Files.first?.trimmingCharacters(in: .whitespacesAndNewlines),
              !path.isEmpty
        else {
            NSSound.beep()
            showInformationalAlert(title: "Go To File", message: "Select one file-history event containing exactly one file or folder.")
            return
        }

        var isDirectory: ObjCBool = false
        guard FileManager.default.fileExists(atPath: path, isDirectory: &isDirectory) else {
            NSSound.beep()
            showInformationalAlert(title: "Go To File", message: "That file or folder no longer exists.")
            return
        }

        let url = URL(fileURLWithPath: path)
        if isDirectory.boolValue {
            NSWorkspace.shared.open(url)
        } else {
            NSWorkspace.shared.activateFileViewerSelecting([url])
        }
    }

    func historyWindow(_ controller: HistoryWindowController, didMoveFileEvents events: [FileClipboardEvent], direction: Int) {
        settings.fileHistorySortMode = "Manual"
        settings.fileHistorySortDescending = false
        try? settingsStore.save(settings)
        historyWindow.configureSort(
            textSortMode: settings.sortMode,
            textDescending: settings.sortDescending,
            fileSortMode: settings.fileHistorySortMode,
            fileDescending: settings.fileHistorySortDescending,
            selectedTab: settings.lastSelectedTab,
            selectedHistoryTab: settings.lastSelectedHistoryTab,
            historyTabOrder: settings.historyTabOrder,
            linksHistoryEnabled: settings.linksHistoryEnabled,
            richTextHistoryEnabled: settings.richTextHistoryEnabled,
            groupFilter: settings.groupFilter
        )
        fileStore.moveEvents(ids: events.map(\.Id), direction: direction)
    }

    func historyWindowDidRequestClearNormalFileHistory(_ controller: HistoryWindowController) {
        fileStore.clearNormal()
    }

    func historyWindowDidRequestRemoveUnavailableFileHistory(_ controller: HistoryWindowController) {
        fileStore.removeUnavailable()
    }

    func historyWindow(_ controller: HistoryWindowController, didChangeHistoryTab tab: String) {
        settings.lastSelectedHistoryTab = HistoryTabID.normalize(tab, linksEnabled: settings.linksHistoryEnabled, richTextEnabled: settings.richTextHistoryEnabled)
        settings.lastSelectedTab = settings.lastSelectedHistoryTab == HistoryTabID.files ? 1 : 0
        try? settingsStore.save(settings)
        refreshHistoryWindow()
    }

    func historyWindow(_ controller: HistoryWindowController, didChangeHistoryTabOrder order: [String]) {
        settings.historyTabOrder = HistoryTabID.normalizeOrder(order)
        try? settingsStore.save(settings)
    }

    func historyWindow(_ controller: HistoryWindowController, didChangeSortMode sortMode: String, fileHistory: Bool) {
        if fileHistory {
            settings.fileHistorySortMode = sortMode
            settings.fileHistorySortDescending = defaultFileSortDescending(sortMode)
        } else {
            settings.sortMode = sortMode
            settings.sortDescending = defaultTextSortDescending(sortMode)
        }
        try? settingsStore.save(settings)
        historyWindow.configureSort(
            textSortMode: settings.sortMode,
            textDescending: settings.sortDescending,
            fileSortMode: settings.fileHistorySortMode,
            fileDescending: settings.fileHistorySortDescending,
            selectedTab: settings.lastSelectedTab,
            selectedHistoryTab: settings.lastSelectedHistoryTab,
            historyTabOrder: settings.historyTabOrder,
            linksHistoryEnabled: settings.linksHistoryEnabled,
            richTextHistoryEnabled: settings.richTextHistoryEnabled,
            groupFilter: settings.groupFilter
        )
        refreshHistoryWindow()
    }

    func historyWindowDidToggleSortDirection(_ controller: HistoryWindowController, fileHistory: Bool) {
        if fileHistory {
            settings.fileHistorySortDescending.toggle()
        } else {
            settings.sortDescending.toggle()
        }
        try? settingsStore.save(settings)
        historyWindow.configureSort(
            textSortMode: settings.sortMode,
            textDescending: settings.sortDescending,
            fileSortMode: settings.fileHistorySortMode,
            fileDescending: settings.fileHistorySortDescending,
            selectedTab: settings.lastSelectedTab,
            selectedHistoryTab: settings.lastSelectedHistoryTab,
            historyTabOrder: settings.historyTabOrder,
            linksHistoryEnabled: settings.linksHistoryEnabled,
            richTextHistoryEnabled: settings.richTextHistoryEnabled,
            groupFilter: settings.groupFilter
        )
        refreshHistoryWindow()
    }

    func historyWindow(_ controller: HistoryWindowController, didChangeGroupFilter groupFilter: String) {
        settings.historyFilterType = "Group"
        settings.groupFilter = groupFilter.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty ? "All" : groupFilter
        try? settingsStore.save(settings)
        refreshHistoryWindow()
    }

    func historyWindow(_ controller: HistoryWindowController, didChangeDeviceFilter deviceFilter: String) {
        settings.historyFilterType = "Device"
        settings.deviceFilter = deviceFilter.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty ? "All" : deviceFilter
        try? settingsStore.save(settings)
        refreshHistoryWindow()
    }

    func historyWindowDidDisableDeletionConfirmation(_ controller: HistoryWindowController) {
        settings.confirmDeletions = false
        try? settingsStore.save(settings)
    }

    func historyWindowDidRequestPreferences(_ controller: HistoryWindowController) {
        showPreferences(nil)
    }

    func historyWindowDidRequestManual(_ controller: HistoryWindowController) {
        openManual(nil)
    }

    func historyWindowDidRequestUpdateCheck(_ controller: HistoryWindowController) {
        checkForUpdates(nil)
    }

    func historyWindowDidRequestProjectPage(_ controller: HistoryWindowController) {
        openProjectPage(nil)
    }

    func historyWindowDidRequestDiagnostics(_ controller: HistoryWindowController) {
        showDiagnostics(nil)
    }

    func historyWindowDidRequestSecrets(_ controller: HistoryWindowController) {
        showSecrets(nil)
    }

    func historyWindowDidHide(_ controller: HistoryWindowController) {
		if let window = controller.window { openManagedWindowIDs.remove(ObjectIdentifier(window)) }
		updateActivationPolicyForWindows()
        let pasteAfterActivation = pasteAfterHistoryHide
        pasteAfterHistoryHide = false
		let anotherWindowIsOpen = !openManagedWindowIDs.isEmpty
		if pasteAfterActivation || !anotherWindowIsOpen {
			restorePreviousFrontmostApplication(pasteAfterActivation: pasteAfterActivation)
		} else {
			previousFrontmostProcessIdentifier = nil
		}
    }

    func secretsWindow(_ controller: SecretsWindowController, quickPaste secret: SecretEntry) {
        quickPaste(secret: secret)
    }

    func secretsWindowDidChangeSecrets(_ controller: SecretsWindowController) {
        registerHotkeys()
    }

    func preferencesWindowShowSyncRules(_ controller: PreferencesWindowController) {
        if syncRulesWindow == nil {
            syncRulesWindow = SyncRulesWindowController(store: store)
        }
		presentManagedWindow(syncRulesWindow?.window) {
			syncRulesWindow?.showWindow(nil)
			NSApp.activate(ignoringOtherApps: true)
		}
    }

    func preferencesWindow(_ controller: PreferencesWindowController, didUpdate settings: ClipmanSettings,
                           passwordToSave: String?, completion: @escaping (Bool) -> Void) {
        completion(applyPreferences(settings, passwordToSave: passwordToSave))
    }

    private func applyPreferences(_ settings: ClipmanSettings, passwordToSave: String?) -> Bool {
        if isServerStorageEnabled(settings), ServerSettingsSanitizer.cleanToken(settings.serverToken).isEmpty {
            showInformationalAlert(title: "Clipman could not save Preferences",
                                   message: ServerTokenStore.TokenError.missing.localizedDescription)
            return false
        }
        let previousSettings = self.settings!
        clipMergeDetector.reset()
        let previousDatabasePath = previousSettings.databasePath
        let previousPassword = currentDatabasePassword(for: previousDatabasePath)
        let requestedPassword = passwordToSave?.isEmpty == false ? passwordToSave! : previousPassword
        var localDatabasesRekeyed = false
        if requestedPassword != previousPassword {
            do {
                try LocalDatabasePasswordMigrator.migrate(
                    textHistoryURL: textHistoryURL(for: previousSettings),
                    fileHistoryURL: fileHistoryURL(for: previousSettings),
                    secretsURL: secretsURL(for: previousSettings),
                    from: previousPassword,
                    to: requestedPassword
                )
                localDatabasesRekeyed = true
            } catch {
                showInformationalAlert(title: "Clipman could not change the history password", message: error.localizedDescription)
                return false
            }
        }
        do {
            try serverTokens.save(settings, previous: previousSettings) { try settingsStore.save(settings) }
        } catch {
            if localDatabasesRekeyed {
                try? LocalDatabasePasswordMigrator.migrate(
                    textHistoryURL: textHistoryURL(for: previousSettings),
                    fileHistoryURL: fileHistoryURL(for: previousSettings),
                    secretsURL: secretsURL(for: previousSettings),
                    from: requestedPassword,
                    to: previousPassword
                )
            }
            if let keychainError = error as? KeychainError {
                RuntimeLogger.write("Could not save the server token in Keychain.", error: keychainError)
                showInformationalAlert(title: "Clipman could not save the server token",
                                       message: "Check Keychain access and try saving again. \(keychainError.localizedDescription)")
            } else {
                showInformationalAlert(title: "Clipman could not save Preferences", message: error.localizedDescription)
            }
            return false
        }
        self.settings = settings
        if let passwordToSave, !passwordToSave.isEmpty {
            applyDatabasePassword(passwordToSave, for: settings.databasePath)
        } else if settings.rememberDatabasePassword,
                  let password = sessionPassword(for: settings.databasePath),
                  !password.isEmpty {
            try? keychain.save(password: password, for: settings.databasePath)
        }
        if !settings.rememberDatabasePassword {
            try? keychain.delete(for: settings.databasePath)
            try? keychain.delete(for: previousDatabasePath)
        }
        sounds.useDataFolder(settingsStore.dataFolder(for: settings))
        sounds.isEnabled = settings.soundsEnabled
        monitor.isEnabled = settings.monitoringEnabled
        monitor.ignoredApplications = settings.ignoredApplications
        monitor.captureUniversalClipboard = settings.captureUniversalClipboard
        monitor.includeImagesInRichTextHistory = settings.richTextHistoryEnabled && settings.includeImagesInRichTextHistory
        monitor.clipMergeEnabled = settings.clipMergeEnabled
        monitor.alsoAddCopiedImageFilesToRichTextHistory = EmbeddedImageFileImport.automaticCaptureEnabled(
            richTextHistoryEnabled: settings.richTextHistoryEnabled,
            includeImagesEnabled: settings.includeImagesInRichTextHistory,
            alsoAddCopiedImageFilesEnabled: settings.alsoAddCopiedImageFilesToRichTextHistory
        )
        updateStatusItem()
        applyStartupRegistration(showErrors: true)
        registerHotkeys()
        configureHistoryQuickCopyState()
        resetRemoteClipboardBaseline()
        scheduleUpdateChecks()
        scheduleServerRecoveryChecks()
        if settings.pasteAfterEnter, !CGPreflightPostEventAccess() {
            DispatchQueue.main.async {
                _ = CGRequestPostEventAccess()
            }
        }
        seedServerCacheFromConfiguredDatabase()
        let password = currentDatabasePassword(for: settings.databasePath)
        store.setMachineName(settings.deviceName)
        store.setDatabaseURL(textHistoryURL(for: settings), password: password)
        configureTextHistoryServerStorage()
        fileStore = FileHistoryStore(databaseURL: fileHistoryURL(for: settings), machineName: settings.deviceName, password: password)
        fileStore.delegate = self
        fileStore.load()
        secretStore.setDatabaseURL(secretsURL(for: settings))
        remoteSecretsAuthorized = false
        pendingRemoteSecretPaste = nil
        historyProcess?.send(.closeSecrets)
		secretsWindow?.close()
		secretsWindow = nil
        historyWindow.configureSort(
            textSortMode: settings.sortMode,
            textDescending: settings.sortDescending,
            fileSortMode: settings.fileHistorySortMode,
            fileDescending: settings.fileHistorySortDescending,
            selectedTab: settings.lastSelectedTab,
            selectedHistoryTab: settings.lastSelectedHistoryTab,
            historyTabOrder: settings.historyTabOrder,
            linksHistoryEnabled: settings.linksHistoryEnabled,
            richTextHistoryEnabled: settings.richTextHistoryEnabled,
            groupFilter: settings.groupFilter,
            historyFilterType: settings.historyFilterType,
            deviceFilter: settings.deviceFilter,
            confirmDeletions: settings.confirmDeletions
        )
        refreshHistoryWindow()
        rebuildMenu()
        return true
    }

    private func configureHistoryProcess() {
        let executable = HistoryProcess.bundleURL.appendingPathComponent("Contents/MacOS/ClipmanWindow")
        guard FileManager.default.isExecutableFile(atPath: executable.path) else { return }
        let process = HistoryProcess(executable: executable)
        historyProcess = process
        process.onReady = { [weak self] in self?.historyProcessDidStart() }
        process.onCommand = { [weak self] command in self?.handleHistoryCommand(command) }
        process.onExit = { [weak self] in self?.historyProcessDidExit() }
    }

    private func openHistoryProcess(_ process: HistoryProcess, tab: String? = nil, quickClip: Bool = false) {
        if !remoteHistoryVisible { rememberPreviousFrontmostApplication() }
        if !process.hasWindowProcess {
            do {
                try process.launch()
            } catch {
                RuntimeLogger.write("Could not open the Clipman History process.", error: error)
                showInformationalAlert(title: "Could Not Open History", message: "Restart Clipman and try again.")
                return
            }
        }
        process.cancelCloseRequest()
        pendingHistoryShow = true
        pendingHistoryTab = tab ?? pendingHistoryTab
        if quickClip { pendingQuickClip = !remoteHistoryVisible }
        remoteHistoryVisible = true
        if process.isReady { historyProcessDidStart() }
    }

    @discardableResult
    private func presentInHistoryProcess(_ event: HistoryEvent) -> Bool {
        guard let process = historyProcess else { return false }
        if process.isReady {
            process.send(event)
            return true
        }
        pendingForegroundEvent = event
        guard !process.hasWindowProcess else { return true }
        rememberPreviousFrontmostApplication()
        do {
            try process.launch()
            return true
        } catch {
            pendingForegroundEvent = nil
            RuntimeLogger.write("Could not open the Clipman window process.", error: error)
            return false
        }
    }

    private func historyProcessDidStart() {
        guard let historyProcess, historyProcess.isReady else { return }
        if pendingHistoryShow {
            refreshHistoryWindow()
            if let closeAfter = pendingQuickClip {
                historyProcess.send(.quickClip(closeAfter: closeAfter))
            } else {
                historyProcess.send(.show(tab: pendingHistoryTab))
            }
            pendingHistoryShow = false
            pendingHistoryTab = nil
            pendingQuickClip = nil
        }
        if let event = pendingForegroundEvent {
            // Preferences and Secrets can open before History has sent its configuration.
            historyProcess.updateConfiguration(HistoryConfiguration(settings: settings))
            pendingForegroundEvent = nil
            historyProcess.send(event)
        }
    }

    private func historyProcessDidExit() {
        hotkeys.setRemoteCapture(false)
        let showHistory = pendingHistoryShow
        let tab = pendingHistoryTab
        let quickClip = pendingQuickClip != nil
        let foreground = pendingForegroundEvent
        pendingHistoryShow = false
        pendingHistoryTab = nil
        pendingQuickClip = nil
        pendingForegroundEvent = nil
        remoteHistoryVisible = false
        remoteSecretsAuthorized = false
        pendingRemoteSecretPaste = nil
        historyWindowDidHide(historyWindow)
        if showHistory, let historyProcess { openHistoryProcess(historyProcess, tab: tab, quickClip: quickClip) }
        if let foreground {
            if case .secrets = foreground { remoteSecretsAuthorized = true }
            if !presentInHistoryProcess(foreground), case .secrets = foreground { remoteSecretsAuthorized = false }
        }
    }

    private func secretSummaries() -> [SecretSummary] {
        secretStore.entries().map(SecretSummary.init)
    }

    private func closeHistory(_ controller: HistoryWindowController) {
        if let historyProcess, historyProcess.hasWindowProcess {
            pendingHistoryShow = false
            pendingHistoryTab = nil
            pendingQuickClip = nil
            if !historyProcess.isReady { remoteHistoryVisible = false }
            historyProcess.requestClose()
        } else {
            controller.hide()
        }
    }

    private func refreshHistoryStatus() {
        historyWindow.refreshSteadyStatus()
        historyProcess?.send(.status(historySteadyStatusText()))
    }

    private func reportHistoryStatus(on controller: HistoryWindowController, _ message: String) {
        if let historyProcess, historyProcess.hasWindowProcess {
            historyProcess.send(.feedback(message))
        } else {
            controller.reportPasteStatus(message)
        }
    }

    private func handleHistoryCommand(_ command: HistoryCommand) {
        let controller = historyWindow!
        func entries(_ ids: [String]) -> [ClipEntry] { ids.compactMap { store.entry(id: $0) } }
        func files(_ ids: [String]) -> [FileClipboardEvent] {
            let byID = Dictionary(fileStore.events().map { ($0.Id, $0) }, uniquingKeysWith: { _, latest in latest })
            return ids.compactMap { byID[$0] }
        }

        switch command {
        case .ready, .entriesApplied, .closed: break
        case .showHistory(let tab):
            if let historyProcess { openHistoryProcess(historyProcess, tab: tab) }
        case .historyHidden(let otherWindowsVisible):
            remoteHistoryVisible = false
            if pasteAfterHistoryHide || !otherWindowsVisible { historyWindowDidHide(controller) }
        case .choose(let id, let usingEnter):
            guard let entry = store.entry(id: id) else { return }
            if usingEnter { historyWindow(controller, didChooseUsingEnter: entry) }
            else { historyWindow(controller, didChoose: entry) }
        case .togglePin(let id):
            if let entry = store.entry(id: id) { historyWindow(controller, didTogglePin: entry) }
        case .delete(let id):
            if let entry = store.entry(id: id) { historyWindow(controller, didDelete: entry) }
        case .edit(let id, let name, let text):
            if let entry = store.entry(id: id) { historyWindow(controller, didEdit: entry, name: name, text: text) }
        case .properties(let id, let name, let group, let text, let template, let quickCopy, let hotkey, let mode):
            guard let entry = store.entry(id: id) else { return }
            historyWindow(controller, didUpdateProperties: entry, name: name, group: group, text: text,
                          isTemplate: template, useQuickCopy: quickCopy, quickCopyHotkey: hotkey, quickPasteMode: mode)
        case .quickClip(let name, let group, let text, let pinned, let template):
            historyWindow(controller, didCreateQuickClipWithName: name, group: group, text: text,
                          isPinned: pinned, isTemplate: template)
        case .copy(let ids): historyWindow(controller, didCopy: entries(ids))
        case .copySelection(let text): _ = historyWindow(controller, didCopyTextSelection: text)
        case .copyNameAndContent(let ids): historyWindow(controller, didCopyNameAndContent: entries(ids))
        case .cut(let ids): historyWindow(controller, didCut: entries(ids))
        case .push(let ids): historyWindow(controller, didPushToOtherMachines: entries(ids))
        case .move(let ids, let direction, let visibleIDs):
            moveHistoryEntries(entries(ids), direction: direction, visibleIDs: visibleIDs)
        case .paste(let id, let richText):
            pasteIntoHistory(controller, after: id.flatMap { store.entry(id: $0) }, richText: richText)
        case .saveClipboard: saveCurrentClipboard(nil)
        case .importHistory: historyWindowDidRequestImport(controller)
        case .exportHistory: historyWindowDidRequestExport(controller)
        case .websiteTitle(let id):
            if let entry = store.entry(id: id) { historyWindow(controller, didRequestWebsiteTitleFor: entry) }
        case .cleanTracking(let ids): historyWindow(controller, didCleanURLTracking: entries(ids))
        case .cleanForSharing(let ids): historyWindow(controller, didCleanLinksForSharing: entries(ids))
        case .normalizeLineEndings(let ids, let style):
            historyWindow(controller, didNormalizeLineEndings: entries(ids), style: style)
        case .setGroup(let group, let ids): historyWindow(controller, didSetGroup: group, for: entries(ids))
        case .chooseFiles(let ids): historyWindow(controller, didChooseFileEvents: files(ids))
        case .toggleFilePin(let id):
            if let event = files([id]).first { historyWindow(controller, didTogglePinFileEvent: event) }
        case .deleteFile(let id):
            if let event = files([id]).first { historyWindow(controller, didDeleteFileEvent: event) }
        case .copyFilePaths(let ids): historyWindow(controller, didCopyFilePaths: files(ids))
        case .goToFile(let id):
            if let event = files([id]).first { historyWindow(controller, didRequestGoToFileEvent: event) }
        case .moveFiles(let ids, let direction):
            historyWindow(controller, didMoveFileEvents: files(ids), direction: direction)
        case .clearFiles: historyWindowDidRequestClearNormalFileHistory(controller)
        case .removeUnavailableFiles: historyWindowDidRequestRemoveUnavailableFileHistory(controller)
        case .tab(let tab): historyWindow(controller, didChangeHistoryTab: tab)
        case .tabOrder(let order): historyWindow(controller, didChangeHistoryTabOrder: order)
        case .sort(let mode, let fileHistory):
            historyWindow(controller, didChangeSortMode: mode, fileHistory: fileHistory)
        case .toggleSortDirection(let fileHistory):
            historyWindowDidToggleSortDirection(controller, fileHistory: fileHistory)
        case .groupFilter(let group): historyWindow(controller, didChangeGroupFilter: group)
        case .deviceFilter(let device): historyWindow(controller, didChangeDeviceFilter: device)
        case .disableDeletionConfirmation: historyWindowDidDisableDeletionConfirmation(controller)
        case .captureHotkey(let active): hotkeys.setRemoteCapture(active)
        case .preferences: showPreferences(nil)
        case .savePreferences(let payload, let password):
            historyProcess?.send(.preferencesSaved(applyPreferences(payload.settings, passwordToSave: password)))
        case .syncRules:
            historyProcess?.send(.syncRules(SyncRulesPresentation(
                deviceName: store.syncRulesDeviceName(), readOnly: store.syncRulesReadOnly(),
                document: store.getSyncRules(), subscribedKeys: store.syncSubscribedChannelKeys()
            )))
        case .saveSyncRules(let document):
            historyProcess?.send(.syncRulesSaved(store.setSyncRules(document)))
        case .manual: openManual(nil)
        case .updateCheck: checkForUpdates(nil)
        case .projectPage: openProjectPage(nil)
        case .diagnostics: showDiagnostics(nil)
        case .secrets: showSecrets(nil)
        case .secretsClosed:
            remoteSecretsAuthorized = false
            if let id = pendingRemoteSecretPaste, let secret = secretStore.entry(id: id),
               let target = previousFrontmostProcessIdentifier {
                restorePreviousFrontmostApplication {
                    self.quickPaste(secret: secret, target: target)
                }
            }
            pendingRemoteSecretPaste = nil
        case .secretDetails(let id, let request):
            let entry = remoteSecretsAuthorized ? secretStore.entry(id: id) : nil
            historyProcess?.send(.secretDetails(entry, request: request))
        case .saveSecret(let entry, let request):
            saveRemoteSecret(request: request) { try secretStore.save(entry) }
        case .deleteSecret(let id, let request):
            saveRemoteSecret(request: request) { try secretStore.delete(id: id) }
        case .quickPasteSecret(let id):
            if remoteSecretsAuthorized { pendingRemoteSecretPaste = id }
        case .versionHistory: openVersionHistory(nil)
        case .contact: openContactPage(nil)
        case .donate: openDonatePage(nil)
        case .about: showAbout(nil)
        case .toggleMonitoring: toggleMonitoring(nil)
        case .settingsFolder: openSettingsFolder(nil)
        case .quitClipman: quit(nil)
        }
        historyProcess?.updateConfiguration(HistoryConfiguration(settings: settings))
    }

    private func saveRemoteSecret(request: UUID, change: () throws -> Void) {
        guard remoteSecretsAuthorized else {
            historyProcess?.send(.secretResult([], error: "Open Secrets and unlock it again.", request: request))
            return
        }
        do {
            try change()
            registerHotkeys()
            historyProcess?.send(.secretResult(secretSummaries(), error: nil, request: request))
        } catch {
            historyProcess?.send(.secretResult(secretSummaries(), error: error.localizedDescription, request: request))
        }
    }

    private func refreshHistoryWindow() {
        if let historyProcess, remoteHistoryVisible {
            historyProcess.updateConfiguration(HistoryConfiguration(settings: settings))
        }
        refreshTextEntries()
        refreshFileEvents()
        if remoteHistoryVisible {
            historyProcess?.send(.status(historySteadyStatusText()))
        }
    }

    private func refreshTextEntries() {
        let entries = sortedTextEntries()
        if let historyProcess, remoteHistoryVisible {
            historyProcess.updateEntries(entries)
        } else {
            historyWindow.update(entries: entries)
        }
    }

    private func refreshFileEvents() {
        let files = sortedFileEvents()
        if let historyProcess, remoteHistoryVisible {
            historyProcess.updateFiles(files)
        } else {
            historyWindow.update(fileEvents: files)
        }
    }

    private func supportedImportExportTypes() -> [UTType] {
        [
            UTType(filenameExtension: "clipdb"),
            .json,
            .plainText
        ].compactMap { $0 }
    }

    private func transformSelectedEntries(_ entries: [ClipEntry], transform: (String) -> String) {
        let transformed = entries.map { entry in
            (entry.Id, transform(entry.Text))
        }
        guard !transformed.isEmpty else {
            NSSound.beep()
            return
        }
        store.replaceTexts(transformed.map { (id: $0.0, text: $0.1) })
        monitor.writeInternalText(transformed.map { $0.1 }.joined(separator: selectedEntriesSeparator()))
        sounds.play(.copy)
    }

    func historyWindow(_ controller: HistoryWindowController, didCreateQuickClipWithName name: String, group: String, text: String, isPinned: Bool, isTemplate: Bool) {
        store.addManualEntry(text: text, name: name, group: group, isPinned: isPinned, isTemplate: isTemplate) { [weak self] result in
            guard let self else { return }
            switch result {
            case .saved:
                sounds.play(.copy)
                refreshHistoryWindow()
            case .refused(let reason):
                sounds.play(.skip)
                reportHistoryStatus(on: controller, reason)
            case .failed:
                sounds.play(.skip)
                reportHistoryStatus(on: controller, "Quick Clip could not be saved.")
            }
        }
    }

    private func selectedEntriesSeparator() -> String {
        ClipmanSettings.multipleEntrySeparator(
            mode: settings.multipleEntrySeparatorMode,
            custom: settings.multipleEntryCustomSeparator
        )
    }

    private func showInformationalAlert(title: String, message: String) {
        if historyProcess?.isReady == true {
            historyProcess?.send(.notice(title: title, message: message))
            return
        }
        let alert = NSAlert()
        alert.messageText = title
        alert.informativeText = message
        alert.addButton(withTitle: "OK")
        alert.runModal()
    }

    private func configureHistoryQuickCopyState() {
        historyProcess?.updateConfiguration(HistoryConfiguration(settings: settings))
        historyWindow?.configureQuickCopy(
            showHistoryHotkey: settings.showHistoryHotkey,
            toggleMonitoringHotkey: settings.toggleMonitoringHotkey,
            saveCurrentClipboardHotkey: settings.saveCurrentClipboardHotkey,
            quickClipHotkey: settings.quickClipHotkey,
            quickCopyHotkeys: settings.quickCopyHotkeys,
            quickPasteModes: settings.quickPasteModes
        )
    }

    private func registerHotkeys() {
        hotkeys.register(
            showHistory: settings.showHistoryHotkey,
            toggleMonitoring: settings.toggleMonitoringHotkey,
            saveCurrentClipboard: settings.saveCurrentClipboardHotkey,
            quickClip: settings.quickClipHotkey,
            quickCopies: settings.quickCopyHotkeys,
            secrets: secretHotkeys()
        )
    }

    private func secretHotkeys() -> [String: HotkeyDescriptor] {
        Dictionary(uniqueKeysWithValues: secretStore.entries().compactMap { entry in
            guard let descriptor = HotkeyDescriptor.parse(entry.Hotkey), descriptor.isValid else { return nil }
            return (entry.Id, descriptor)
        })
    }

    private func copyLatestRemoteTextIfNeeded() {
        guard settings.autoCopyLatestRemoteText,
              let entry = store.newestRemoteCreatedEntry(excluding: settings.deviceName)
        else {
            remoteClipboardBaseline = nil
            return
        }

        let stamp = entry.CreatedUnixMs
        guard let baseline = remoteClipboardBaseline else {
            remoteClipboardBaseline = (entry.Id, stamp)
            return
        }
        guard stamp > baseline.stamp || (stamp == baseline.stamp && entry.Id != baseline.id) else { return }
        remoteClipboardBaseline = (entry.Id, stamp)
        monitor.writeInternalText(
            TemplateResolver.resolveEntryText(entry),
            richText: resolvedRichText(entry),
            imageFilename: embeddedImageFilename(for: entry),
            imageCapturedUnixMs: entry.CreatedUnixMs
        )
        sounds.play(.remote)
    }

    private func resolvedRichText(_ entry: ClipEntry) -> RichTextPayload? {
        entry.IsTemplate ? nil : RichTextData.normalize(entry.RichText)
    }

    private func embeddedImageFilename(for entry: ClipEntry) -> String? {
        guard !entry.IsTemplate,
              let image = EmbeddedImageHTML.imageInfo(from: entry.RichText)
        else {
            return nil
        }
        return EmbeddedImageFileNaming.suggestedFilename(
            capturedUnixMs: entry.CreatedUnixMs,
            device: entry.SourceMachine,
            mimeType: image.mimeType
        )
    }

    private func resetRemoteClipboardBaseline() {
        guard settings.autoCopyLatestRemoteText,
              let entry = store?.newestRemoteCreatedEntry(excluding: settings.deviceName)
        else {
            remoteClipboardBaseline = nil
            return
        }
        remoteClipboardBaseline = (entry.Id, entry.CreatedUnixMs)
    }

    private func scheduleUpdateChecks() {
        updateTimer?.invalidate()
        updateTimer = nil
        switch settings.updateCheckFrequency.trimmingCharacters(in: .whitespacesAndNewlines).lowercased() {
        case "atstartup":
            DispatchQueue.main.asyncAfter(deadline: .now() + 2) { [weak self] in
                self?.runUpdateCheck(manual: false)
            }
        case "hourly":
            updateTimer = Timer.scheduledTimer(withTimeInterval: 60 * 60, repeats: true) { [weak self] _ in
                Task { @MainActor in self?.runUpdateCheck(manual: false) }
            }
            DispatchQueue.main.asyncAfter(deadline: .now() + 2) { [weak self] in
                self?.runUpdateCheckIfDue(intervalSeconds: 60 * 60)
            }
        case "daily":
            updateTimer = Timer.scheduledTimer(withTimeInterval: 60 * 60 * 24, repeats: true) { [weak self] _ in
                Task { @MainActor in self?.runUpdateCheck(manual: false) }
            }
            DispatchQueue.main.asyncAfter(deadline: .now() + 2) { [weak self] in
                self?.runUpdateCheckIfDue(intervalSeconds: 60 * 60 * 24)
            }
        default:
            break
        }
    }

    private func scheduleServerRecoveryChecks() {
        serverRecoveryTimer?.invalidate()
        serverRecoveryTimer = nil
        guard isServerStorageEnabled(settings) else { return }
        serverRecoveryTimer = Timer.scheduledTimer(withTimeInterval: 30, repeats: true) { [weak self] _ in
            Task { @MainActor in self?.recoverServerSyncIfNeeded() }
        }
    }

    private func recoverServerSyncIfNeeded() {
        guard isServerStorageEnabled(settings) else { return }
        let status = store.serverSyncStatus()
        let now = TimeUtil.nowUnixMs()
        let stalePoll = status.configured
            && status.lastPollUnixMs > 0
            && now - status.lastPollUnixMs > 120_000
        guard !serverSyncWarning.isEmpty || stalePoll else { return }

        store.retryServerSync()
    }

    private func runUpdateCheckIfDue(intervalSeconds: Int64) {
        let now = TimeUtil.nowUnixMs()
        guard settings.lastUpdateCheckUnixMs == 0 || now - settings.lastUpdateCheckUnixMs >= intervalSeconds * 1000 else { return }
        runUpdateCheck(manual: false)
    }

    private func runUpdateCheck(manual: Bool) {
        settings.lastUpdateCheckUnixMs = TimeUtil.nowUnixMs()
        try? settingsStore.save(settings)
        updates.check(
            currentVersion: Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? "0.0.0",
            manual: manual,
            installSilently: !manual && settings.installUpdatesSilently
        )
    }

    private func sortedTextEntries() -> [ClipEntry] {
        store.entries(sortMode: settings.sortMode, descending: settings.sortDescending)
    }

    private func sortedFileEvents() -> [FileClipboardEvent] {
        fileStore.events(sortMode: settings.fileHistorySortMode, descending: settings.fileHistorySortDescending)
    }

    private func defaultTextSortDescending(_ sortMode: String) -> Bool {
        switch sortMode.trimmingCharacters(in: .whitespacesAndNewlines).uppercased() {
        case "TEXT", "GROUP", "MACHINE", "MANUAL": return false
        default: return true
        }
    }

    private func defaultFileSortDescending(_ sortMode: String) -> Bool {
        sortMode.trimmingCharacters(in: .whitespacesAndNewlines).uppercased() == "TIME"
    }

    private func fileHistoryURL(for settings: ClipmanSettings) -> URL {
        let safeMachine = settings.machineName
            .components(separatedBy: CharacterSet.alphanumerics.inverted)
            .filter { !$0.isEmpty }
            .joined(separator: "-")
        let fileName = "\(safeMachine.isEmpty ? "Mac" : safeMachine)-file-history.clipdb"
        return URL(fileURLWithPath: settings.databasePath).deletingLastPathComponent().appendingPathComponent(fileName)
    }

    private func secretsURL(for settings: ClipmanSettings) -> URL {
        let safeMachine = settings.machineName
            .components(separatedBy: CharacterSet.alphanumerics.inverted)
            .filter { !$0.isEmpty }
            .joined(separator: "-")
        let fileName = "\(safeMachine.isEmpty ? "Mac" : safeMachine)-secrets.clipdb"
        return URL(fileURLWithPath: settings.databasePath)
            .deletingLastPathComponent()
            .appendingPathComponent(fileName)
    }

    private func textHistoryURL(for settings: ClipmanSettings) -> URL {
        guard isServerStorageEnabled(settings) else {
            return URL(fileURLWithPath: settings.databasePath)
        }
        let safeMachine = settings.machineName
            .components(separatedBy: CharacterSet.alphanumerics.inverted)
            .filter { !$0.isEmpty }
            .joined(separator: "-")
        return settingsStore.applicationSupportURL
            .appendingPathComponent("ServerCache", isDirectory: true)
            .appendingPathComponent(safeMachine.isEmpty ? "Mac" : safeMachine, isDirectory: true)
            .appendingPathComponent("clipman-history.clipdb")
    }

    private func seedServerCacheFromConfiguredDatabase() {
        guard isServerStorageEnabled(settings) else { return }
        let cacheURL = textHistoryURL(for: settings)
        guard !FileManager.default.fileExists(atPath: cacheURL.path) else { return }
        let configuredURL = URL(fileURLWithPath: settings.databasePath)
        guard FileManager.default.fileExists(atPath: configuredURL.path) else { return }
        do {
            try FileManager.default.createDirectory(at: cacheURL.deletingLastPathComponent(), withIntermediateDirectories: true)
            try FileManager.default.copyItem(at: configuredURL, to: cacheURL)
        } catch {
            storageUnavailableReasons["text"] = error.localizedDescription
            rebuildMenu()
        }
    }

    private func isServerStorageEnabled(_ settings: ClipmanSettings) -> Bool {
        settings.storageMode.caseInsensitiveCompare("Server") == .orderedSame
    }

    private func configureTextHistoryServerStorage() {
        store.configureServerStorage(
            enabled: isServerStorageEnabled(settings),
            serverURL: settings.serverUrl,
            serverToken: settings.serverToken,
            serverCaCertPEM: settings.serverCaCertPem,
            serverCaHost: settings.serverCaHost
        )
    }

    private func migrateServerTokenToKeychainIfNeeded() throws {
        if settings.serverToken.isEmpty {
            do { settings.serverToken = try serverTokens.load(settings) }
            catch {
                RuntimeLogger.write("Could not read the server token from Keychain.", error: error)
                showInformationalAlert(title: "Clipman could not read the server token",
                                       message: "Check Keychain access and restart Clipman. \(error.localizedDescription)")
            }
            return
        }
        try serverTokens.save(settings, previous: nil) { try settingsStore.save(settings) }
    }

    private func databasePasswordIdentityPath(for path: String) -> String {
        if isServerStorageEnabled(settings) {
            return settings.databasePath
        }
        return path
    }

    private func migrateLegacyKeychainPasswordIfNeeded() {
        guard !settingsStore.loadedSettingsHadRememberDatabasePassword,
              keychain.hasPassword(for: settings.databasePath) else {
            if !settings.rememberDatabasePassword {
                try? keychain.delete(for: settings.databasePath)
            }
            return
        }
        settings.rememberDatabasePassword = true
        try? settingsStore.save(settings)
    }

    private func initialDatabasePassword() -> String {
        let password = currentDatabasePassword(for: settings.databasePath)
        if !password.isEmpty {
            return password
        }
        guard encryptedHistoryExists(for: settings),
              !cancelledPasswordPaths.contains(settings.databasePath)
        else { return "" }
        guard let entered = promptForDatabasePassword(path: settings.databasePath) else {
            cancelledPasswordPaths.insert(settings.databasePath)
            return ""
        }
        applyDatabasePassword(entered, for: settings.databasePath)
        return entered
    }

    private func currentDatabasePassword(for path: String) -> String {
        if settings.rememberDatabasePassword {
            let remembered = keychain.password(for: path)
            if !remembered.isEmpty {
                sessionDatabasePassword = remembered
                sessionPasswordDatabasePath = path
            }
            return remembered
        }
        return sessionPassword(for: path) ?? ""
    }

    private func sessionPassword(for path: String) -> String? {
        guard sessionPasswordDatabasePath == path else { return nil }
        return sessionDatabasePassword
    }

    private func applyDatabasePassword(_ password: String, for path: String) {
        sessionDatabasePassword = password
        sessionPasswordDatabasePath = path
        cancelledPasswordPaths.remove(path)
        if settings.rememberDatabasePassword {
            try? keychain.save(password: password, for: path)
        } else {
            try? keychain.delete(for: path)
        }
        if fileStore != nil {
            fileStore.setPassword(password)
        }
    }

    private func encryptedHistoryExists(for settings: ClipmanSettings) -> Bool {
        ClipDatabaseFile.isEncryptedFile(textHistoryURL(for: settings))
            || ClipDatabaseFile.isEncryptedFile(URL(fileURLWithPath: settings.databasePath))
            || ClipDatabaseFile.isEncryptedFile(fileHistoryURL(for: settings))
            || ClipDatabaseFile.isEncryptedFile(secretsURL(for: settings))
    }

    private func rememberPreviousFrontmostApplication() {
        guard let application = NSWorkspace.shared.frontmostApplication,
              application.processIdentifier != NSRunningApplication.current.processIdentifier,
              application.bundleIdentifier != HistoryForeground.bundleIdentifier
        else { return }
        previousFrontmostProcessIdentifier = application.processIdentifier
    }

    private func restorePreviousFrontmostApplication(pasteAfterActivation: Bool = false, afterActivation: (() -> Void)? = nil) {
        guard let processIdentifier = previousFrontmostProcessIdentifier,
              let application = NSRunningApplication(processIdentifier: processIdentifier),
              !application.isTerminated
        else {
            previousFrontmostProcessIdentifier = nil
            return
        }
        previousFrontmostProcessIdentifier = nil
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.05) {
            self.activatePreviousApplication(
                application,
                pasteAfterActivation: pasteAfterActivation,
                attemptsRemaining: 4,
                afterActivation: afterActivation
            )
        }
    }

    private func activatePreviousApplication(
        _ application: NSRunningApplication,
        pasteAfterActivation: Bool,
        attemptsRemaining: Int,
        afterActivation: (() -> Void)?
    ) {
        guard !application.isTerminated else {
            if pasteAfterActivation {
                sounds.play(.skip)
            }
            return
        }

        application.unhide()
        if #available(macOS 14.0, *) {
            NSApp.yieldActivation(to: application)
            _ = application.activate(from: .current, options: [.activateAllWindows])
        } else {
            NSApp.hide(nil)
            NSApp.deactivate()
            _ = application.activate(options: [.activateAllWindows, .activateIgnoringOtherApps])
        }
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.10) {
            let targetIsFrontmost = NSWorkspace.shared.frontmostApplication?.processIdentifier == application.processIdentifier
            if targetIsFrontmost && !NSApp.isActive {
                afterActivation?()
                if pasteAfterActivation {
                    DispatchQueue.main.asyncAfter(deadline: .now() + 0.15) {
                        guard NSWorkspace.shared.frontmostApplication?.processIdentifier == application.processIdentifier else {
                            self.sounds.play(.skip)
                            return
                        }
                        self.sendPasteKeystroke(to: application.processIdentifier)
                    }
                }
            } else if attemptsRemaining > 0 {
                self.activatePreviousApplication(
                    application,
                    pasteAfterActivation: pasteAfterActivation,
                    attemptsRemaining: attemptsRemaining - 1,
                    afterActivation: afterActivation
                )
            } else if pasteAfterActivation {
                self.sounds.play(.skip)
            }
        }
    }

    private func applyStartupRegistration(showErrors: Bool) {
        RuntimeLogger.debug("Applying login-registration preference.", details: "enabled=\(settings.runAtStartup) showErrors=\(showErrors)")
        do {
            try startup.setEnabled(settings.runAtStartup, appBundleURL: Bundle.main.bundleURL)
            RuntimeLogger.debug("Login-registration preference applied.")
        } catch {
            RuntimeLogger.debug("Login-registration preference failed.", details: "errorType=\(String(describing: type(of: error)))")
            RuntimeLogger.write("Clipman could not update its login item.", error: error)
            guard showErrors else { return }
            let alert = NSAlert(error: error)
            alert.messageText = "Could Not Update Login Setting"
            alert.informativeText = "Clipman could not update its LaunchAgent. Try moving Clipman to Applications and saving Preferences again."
            alert.runModal()
        }
    }
}

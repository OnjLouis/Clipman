import AppKit

@MainActor
enum ClipmanMenus {
    static func install(for target: NSObject & NSMenuDelegate) {
		let mainMenu = NSMenu(title: "Clipman")
		let appMenu = NSMenu(title: "Clipman")
		mainMenu.addItem(mainMenuRoot("Clipman", submenu: appMenu))
		appMenu.addItem(mainMenuItem("About Clipman", action: NSSelectorFromString("showAbout:"), target: target))
		appMenu.addItem(.separator())
		appMenu.addItem(mainMenuItem("Preferences...", action: NSSelectorFromString("showPreferences:"), key: ",", target: target))
		appMenu.addItem(mainMenuItem("Check for Updates...", action: NSSelectorFromString("checkForUpdates:"), key: String(UnicodeScalar(NSF1FunctionKey)!), modifiers: [.shift], target: target))
		appMenu.addItem(mainMenuItem("Secrets...", action: NSSelectorFromString("showSecrets:"), key: "e", modifiers: [.command, .shift], target: target))
		appMenu.addItem(mainMenuItem("Toggle Monitoring", action: NSSelectorFromString("toggleMonitoring:"), target: target))
		appMenu.addItem(.separator())
		appMenu.addItem(mainMenuItem("Hide Clipman", action: NSSelectorFromString("hideClipman:"), key: "h", target: target))
		appMenu.addItem(mainMenuItem("Quit Clipman", action: NSSelectorFromString("quit:"), key: "q", target: target))

		for title in ["File", "Edit", "Actions", "Groups", "Quick Paste", "View"] {
			let menu = NSMenu(title: title)
			menu.delegate = target
			mainMenu.addItem(mainMenuRoot(title, submenu: menu))
		}

		let windowMenu = NSMenu(title: "Window")
		windowMenu.addItem(mainMenuItem("Show History", action: NSSelectorFromString("showHistory:"), target: target))
		windowMenu.addItem(mainMenuItem("Show File History", action: NSSelectorFromString("showFileHistory:"), target: target))
		windowMenu.addItem(mainMenuItem("Show Preferences", action: NSSelectorFromString("showPreferences:"), target: target))
		windowMenu.addItem(.separator())
		windowMenu.addItem(mainMenuItem("Minimize", action: NSSelectorFromString("minimizeFrontWindow:"), key: "m", target: target))
		mainMenu.addItem(mainMenuRoot("Window", submenu: windowMenu))
		NSApp.windowsMenu = windowMenu

		let helpMenu = NSMenu(title: "Help")
		helpMenu.addItem(mainMenuItem("Help for Focused Control", action: NSSelectorFromString("showContextHelp:"), key: String(UnicodeScalar(NSF1FunctionKey)!), modifiers: [], target: target))
		helpMenu.addItem(mainMenuItem("Clipman Manual", action: NSSelectorFromString("openManual:"), target: target))
		helpMenu.addItem(mainMenuItem("Version History...", action: NSSelectorFromString("openVersionHistory:"), target: target))
		helpMenu.addItem(mainMenuItem("Project Page", action: NSSelectorFromString("openProjectPage:"), key: String(UnicodeScalar(NSF1FunctionKey)!), modifiers: [.control], target: target))
		helpMenu.addItem(mainMenuItem("Contact", action: NSSelectorFromString("openContactPage:"), target: target))
		helpMenu.addItem(mainMenuItem("Donate", action: NSSelectorFromString("openDonatePage:"), target: target))
		helpMenu.addItem(.separator())
		helpMenu.addItem(mainMenuItem("Diagnostics...", action: NSSelectorFromString("showDiagnostics:"), key: String(UnicodeScalar(NSF1FunctionKey)!), modifiers: [.option], target: target))
		helpMenu.addItem(mainMenuItem("Open Settings Folder", action: NSSelectorFromString("openSettingsFolder:"), target: target))
		mainMenu.addItem(mainMenuRoot("Help", submenu: helpMenu))
		NSApp.helpMenu = helpMenu
		NSApp.mainMenu = mainMenu
    }

    static func updateMonitoringItem(hotkey: HotkeyDescriptor, title: String = "Toggle Monitoring", enabled: Bool = true) {
        guard let menu = NSApp.mainMenu?.item(withTitle: "Clipman")?.submenu,
              let item = menu.items.first(where: { $0.action == NSSelectorFromString("toggleMonitoring:") }) else { return }
        // Carbon owns the global shortcut. Display it without binding a second action in AppKit.
        item.title = "\(title) (\(hotkey.description))"
        item.isEnabled = enabled
    }

	private static func mainMenuRoot(_ title: String, submenu: NSMenu) -> NSMenuItem {
		let item = NSMenuItem(title: title, action: nil, keyEquivalent: "")
		item.submenu = submenu
		return item
	}

	private static func mainMenuItem(_ title: String, action: Selector, key: String = "", modifiers: NSEvent.ModifierFlags = [.command], target: NSObject) -> NSMenuItem {
		let item = NSMenuItem(title: title, action: action, keyEquivalent: key)
		item.keyEquivalentModifierMask = modifiers
		item.target = target
		return item
	}

	static func update(_ menu: NSMenu, for target: NSObject, history: HistoryWindowController) {
		let historyIsKey = NSApp.keyWindow === history.window
		let useStandardEditMenu = menu.title == "Edit" && (!historyIsKey || NSApp.keyWindow?.firstResponder is NSTextView)
		menu.autoenablesItems = useStandardEditMenu
		menu.removeAllItems()
		if menu.title == "File" {
			menu.addItem(mainMenuItem("New Quick Clip...", action: NSSelectorFromString("showQuickClip:"), key: "n", target: target))
			menu.addItem(.separator())
		}
		if useStandardEditMenu {
			for (title, action, key) in [
				("Cut", #selector(NSText.cut(_:)), "x"),
				("Copy", #selector(NSText.copy(_:)), "c"),
				("Paste", #selector(NSText.paste(_:)), "v"),
				("Select All", #selector(NSText.selectAll(_:)), "a")
			] {
				menu.addItem(mainMenuItem(title, action: action, key: key, target: target))
				menu.items.last?.target = nil
			}
		} else {
			history.populateNativeMenu(menu, enabled: historyIsKey)
		}
		if menu.title == "File" {
			menu.addItem(.separator())
			menu.addItem(mainMenuItem("Save Current Clipboard to History", action: NSSelectorFromString("saveCurrentClipboard:"), target: target))
			menu.addItem(.separator())
			let close = mainMenuItem("Close Window", action: NSSelectorFromString("closeFrontWindow:"), key: "w", target: target)
			close.isEnabled = NSApp.keyWindow != nil
			menu.addItem(close)
		}
	}

}

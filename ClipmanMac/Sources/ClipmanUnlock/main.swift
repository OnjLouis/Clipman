import AppKit

private struct UnlockRequest: Decodable {
    let title: String
    let message: String
    let fieldLabel: String?
}

@MainActor
final class UnlockApplication: NSObject, NSApplicationDelegate {
    func applicationDidFinishLaunching(_ notification: Notification) {
        DispatchQueue.main.async { self.presentRequest() }
    }

    private func presentRequest() {
        defer { NSApp.terminate(nil) }
        guard let input = try? FileHandle.standardInput.readToEnd(),
              let request = try? JSONDecoder().decode(UnlockRequest.self, from: input) else { return }

        let alert = NSAlert()
        alert.messageText = request.title
        alert.informativeText = request.message
        guard let fieldLabel = request.fieldLabel else {
            alert.addButton(withTitle: "OK")
            NSApp.activate(ignoringOtherApps: true)
            alert.runModal()
            return
        }

        let field = NSSecureTextField(frame: NSRect(x: 0, y: 0, width: 360, height: 24))
        field.setAccessibilityLabel(fieldLabel)
        alert.addButton(withTitle: "Unlock")
        alert.addButton(withTitle: "Cancel").keyEquivalent = "\u{1b}"
        alert.accessoryView = field
        alert.window.initialFirstResponder = field
        let monitor = NSEvent.addLocalMonitorForEvents(matching: .keyDown) { event in
            guard event.modifierFlags.intersection([.command, .option, .control, .shift]) == [.command],
                  let editor = NSApp.keyWindow?.firstResponder as? NSTextView else { return event }
            switch event.charactersIgnoringModifiers?.lowercased() {
            case "a": editor.selectAll(nil)
            case "c": editor.copy(nil)
            case "v": editor.paste(nil)
            case "x": editor.cut(nil)
            default: return event
            }
            return nil
        }
        defer { if let monitor { NSEvent.removeMonitor(monitor) } }
        NSApp.activate(ignoringOtherApps: true)
        guard alert.runModal() == .alertFirstButtonReturn,
              let reply = try? JSONEncoder().encode(field.stringValue) else { return }
        try? FileHandle.standardOutput.write(contentsOf: reply)
    }
}

let app = NSApplication.shared
let delegate = UnlockApplication()
app.delegate = delegate
app.run()

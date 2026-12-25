# Clipman Web handoff

Clipman Server's browser client supports an explicit, cross-platform handoff
mode for host applications that open the server's `/web/` page.

Launch the configured HTTPS address with a URL fragment:

```text
https://clipman.example/web/#handoff=return
```

The fragment is processed in the browser and is not sent to Clipman Server. It
must never contain a server token, history password, clip, or other secret.

In handoff mode, Clipman Web changes plain-text and formatted-copy labels to
**Copy and return**. After a successful browser clipboard write, it returns with
`history.back()` when browser history is available. Otherwise it reports that
the entry was copied and instructs the user to return to the previous
application and paste.

This is the same behavior for Windows, macOS, Linux, iOS, Android, BT Speak, and
BT Braille browsers. Platform-specific code remains in the launcher, not in
Clipman Web.

Clipboard permission denial continues to use the existing selected-text dialog.
That dialog never claims a copy succeeded and never attempts to execute a paste
in another application.

## Launcher examples

- BT Speak or BT Braille: a source-only BT Code project stores the HTTPS URL and
  opens it through the supported desktop-browser helper with `#handoff=return`.
- Desktop browsers: an external launcher opens the same URL in the user's
  configured browser.
- iOS and Android: a system browser or small URL launcher opens the same URL.
- Browser extension: open a tab to the configured origin and fragment. Do not
  store the Clipman token or history password in extension storage.

The mode contains no account data and does not change Clipman Server
authentication, encryption, synchronization, WebAssembly, CSP, cache policy,
or inactivity disconnect behavior.

## Structured history model

The page's ephemeral model contains:

- Stable entry ID, name, text, group, source device and creation time.
- Pinned, truncated-preview, rich-text, RTF-only and image flags.
- Group folder counts and source-device counts for the selected content area.
- Pinned count and oldest/newest history dates.
- Scope state for content area, group, device, pinned-only selection and page.

The UI may isolate one group or device, show recent or historical pages, and
send Quick Clip text to a selected group. Sensitive filter values must be chosen
inside the connected page; they must not be added to the launch fragment.

Scope controls limit presentation after the WebAssembly worker has decrypted
the subscribed history. They are not a server-side access-control boundary and
do not expose Secrets, file history, templates, editing, or deletion.

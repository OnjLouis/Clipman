# Clip Kid and Clipman Web device handoff

## Why "Clip Kid"

Clip Kid is the proposed small companion for BT Speak and BT Braille. The name is
deliberately light: it is useful like Clipman, but it is a kid for now, not a
full Clipman client.

The available BT Code and browser APIs do not currently provide reliable
cross-platform notification of arbitrary clipboard changes. Clip Kid therefore
uses explicit search, Refresh, Copy, and Quick Clip actions. It must not pretend
that it knows a remote or system clipboard changed in real time.

The smile is recognition of that boundary, not a claim that the missing
capability is unimportant. Real-time awareness may be added later through
Clipman-specific events or platform notification APIs, after the privacy,
battery, permission, and background-lifecycle behavior has been reviewed.

## Proposal

Add device handoff to the existing Clipman Web client:

- A fragment-only `#handoff=return` mode.
- **Copy and return** for plain, rich, image fallback, and manual-copy flows.
- A browser-side rich view model for recency, history, folders/groups, source
  devices, pinned content, links, Rich Text, RTF fallback, embedded images, and
  exact-copy state.
- Selective scopes that isolate the rendered view by group, source device,
  content area, pinned state, and search.
- Quick Clip with an optional group so text can be sent back into the expected
  folder.
- No plaintext history endpoint, bridge, native binary, or stored web login.

The existing WebAssembly worker continues to own decryption, identity
derivation, synchronization, merge, conflict handling, and rich document
retrieval. The user interface only renders the transient model.

## Platform behavior

The Clipman Server and `/web/` client remain platform-independent.

- **BT Speak and BT Braille:** a source-only BT Code launcher stores only a
  configured HTTPS `/web/` address and opens it in BT Web.
- **Windows, macOS, Linux:** native Clipman remains the full client. A browser
  or launcher can use `/web/` and the same handoff behavior without changing
  native synchronization.
- **iOS and Android:** system browsers can use the same URL. Native Clipman
  remains available for device clipboard monitoring and platform-specific
  behavior that the browser cannot provide.
- **Browser extension or future PWA:** use the handoff URL convention only. Do
  not store the Clipman token, history password, or unlocked history in
  extension or web storage.

## Data isolation boundary

Folder, device, pinned, search, and content scopes limit what the connected UI
presents and offers for copy. They are not server-side authorization boundaries:
the browser still downloads the subscribed encrypted history required by its
sync engine.

Secrets, desktop file history, templates, edit, delete, server administration,
and unrestricted exports remain excluded. Rich Text is sanitized by the
existing browser path before display or copy.

## Review questions

1. Should the handoff fragment be named `#handoff=return`, or should Clipman
   use a generic `#open=external` convention?
2. Should folder and device filters be exposed in every web view or only in an
   explicit device-friendly mode?
3. Should a future web-client event protocol notify a host launcher that an
   encrypted sync changed, while leaving the plaintext and credentials in the
   browser?
4. Is a PWA installation acceptable given the current no-storage and no-service
   worker privacy design?
5. Which native platforms would benefit from using this shared handoff mode
   rather than only BT Speak and BT Braille?

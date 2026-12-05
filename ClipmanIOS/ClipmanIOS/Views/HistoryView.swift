import SwiftUI
import UIKit

struct HistoryView: View {
    @EnvironmentObject private var app: ClipmanAppModel
    @State private var pendingDeleteEntry: ClipEntry?
    @State private var pendingWebsiteTitleItem: LinkExtractor.LinkItem?
    @State private var imageShareFile: EmbeddedImageShareFile?
    @State private var showingHistoryFilter = false
    @State private var moreActionPresentation: HistoryMoreActionPresentation?
    @State private var pendingMoreAction: HistoryMoreAction?
    @State private var bottomRequests: [ClipmanAppModel.Section: Int] = [:]
    @State private var historyFocusRequest: HistoryRowFocusRequest?
    @AccessibilityFocusState private var statusIsFocused: Bool

    var body: some View {
        NavigationStack {
            ScrollViewReader { proxy in
                VStack(spacing: 8) {
                    controls
                    TabView(selection: selectedSectionBinding) {
                        ForEach(app.visibleSections) { section in
                            entryList(for: section)
                                .tag(section)
                                .accessibilityLabel("\(section.rawValue) clipboard history")
                        }
                    }
                    .tabViewStyle(.page(indexDisplayMode: .never))
                    statusBar(proxy: proxy)
                }
            }
            .navigationTitle("Clipman")
            .toolbar {
                ToolbarItemGroup(placement: .topBarTrailing) {
                    PasteButton(payloadType: MobileClipboardPayload.self) { values in
                        app.addPastedClipboardPayload(values.first)
                    }
                        .accessibilityHint("Adds the current iOS clipboard text and available formatting to Clipman.")
                    QuickClipToolbarButton {
                        app.beginQuickClip()
                    }
                    .frame(width: 44, height: 44)
                    Button("More", systemImage: "ellipsis.circle") {
                        // Keep the first presentation from capturing an earlier empty state value.
                        moreActionPresentation = HistoryMoreActionPresentation(
                            sections: HistoryMoreActionSections.available(
                                from: app.visibleSections,
                                selected: app.selectedSection
                            )
                        )
                    }
                    .accessibilityLabel("More")
                    .accessibilityHint("Shows history sections and settings.")
                }
            }
            .refreshable {
                await app.refresh(showStatus: true)
            }
            .accessibilityAction(.magicTap) {
                app.requestClipboardImport()
            }
            .onChange(of: app.status) { newStatus in
                app.announceStatus(newStatus)
            }
            .sheet(isPresented: Binding(
                get: { app.showingEntryView },
                set: { if !$0 { app.closeViewedEntry() } }
            ), onDismiss: restoreHistoryFocus) {
                if let entry = app.viewedEntry {
                    EntryView(entry: entry)
                }
            }
            .sheet(isPresented: $app.showingEntryEdit) {
                if let draft = app.entryEditDraft {
                    EntryEditView(entryEditDraft: draft)
                }
            }
            .sheet(isPresented: $app.showingQuickClip) {
                EntryEditView(quickClipDraft: app.quickClipDraft ?? ClipEntry())
            }
            .sheet(item: $imageShareFile) { file in
                EmbeddedImageShareSheet(file: file) { completed, error in
                    Task { @MainActor in
                        imageShareFile = nil
                        if let error {
                            app.setTransientStatus("Image could not be shared: \(error.localizedDescription)")
                        } else if completed {
                            app.setTransientStatus("Image shared.")
                        } else {
                            app.setTransientStatus("Sharing cancelled.")
                        }
                    }
                }
                .onDisappear { file.remove() }
            }
            .sheet(isPresented: $showingHistoryFilter) {
                HistoryFilterChooser()
                    .environmentObject(app)
            }
            .sheet(item: $moreActionPresentation, onDismiss: performPendingMoreAction) { presentation in
                HistoryMoreActionsSheet(sections: presentation.sections) { action in
                    pendingMoreAction = action
                    moreActionPresentation = nil
                }
            }
            .alert("Delete clipboard entry?", isPresented: Binding(
                get: { pendingDeleteEntry != nil },
                set: { if !$0 { pendingDeleteEntry = nil } }
            )) {
                Button("Cancel", role: .cancel) { pendingDeleteEntry = nil }
                Button("Delete", role: .destructive) {
                    guard let entry = pendingDeleteEntry else { return }
                    pendingDeleteEntry = nil
                    performDelete(entry)
                }
            } message: {
                Text("This removes the entry from synchronized history.")
            }
            .confirmationDialog("Use Website Title as Name?", isPresented: Binding(
                get: { pendingWebsiteTitleItem != nil },
                set: { if !$0 { pendingWebsiteTitleItem = nil } }
            ), titleVisibility: .visible) {
                Button("Cancel", role: .cancel) { pendingWebsiteTitleItem = nil }
                Button("Use Website Title") {
                    guard let item = pendingWebsiteTitleItem else { return }
                    pendingWebsiteTitleItem = nil
                    Task { await app.useWebsiteTitleAsName(entryID: item.entry.Id, url: item.url) }
                }
            } message: {
                Text("Clipman will contact \(pendingWebsiteTitleItem?.url.host ?? "the website") once to read the page title. The website can see that it was contacted. Clipman sends the selected link request, but no cookies, credentials or other clipboard content.")
            }
        }
    }

    private func restoreHistoryFocus() {
        guard app.isUnlocked, !app.showingEntryView else { return }
        let saved = app.readingState.historyFocusID
        let valid = app.selectedSection == .links
            ? app.visibleLinkItems.map { linkFocusID($0.id) }
            : app.visibleEntries.map { entryFocusID($0.Id) }
        guard let saved, valid.contains(saved) else { return }
        Task { @MainActor in
            await Task.yield()
            historyFocusRequest = HistoryRowFocusRequest(target: saved)
        }
    }

    private func performPendingMoreAction() {
        guard let action = pendingMoreAction else { return }
        pendingMoreAction = nil
        switch action {
        case .section(let section):
            app.switchSection(section)
        case .settings:
            app.showingSettings = true
        }
    }

    private var controls: some View {
        VStack(spacing: 8) {
            HStack {
                Button("Filter: \(app.historyFilter.value.isEmpty ? "All" : app.historyFilter.value)") {
                    showingHistoryFilter = true
                }
                .accessibilityHint("Shows groups and devices.")

                Spacer()

                if app.isRefreshing {
                    ProgressView()
                        .accessibilityLabel("Refreshing")
                }
            }
            .font(.callout)

            TextField("Search", text: $app.searchText)
                .textFieldStyle(.roundedBorder)
                .accessibilityLabel("Search history")
        }
        .padding(.horizontal)
    }

    private var selectedSectionBinding: Binding<ClipmanAppModel.Section> {
        Binding(
            get: { app.selectedSection },
            set: { app.switchSection($0) }
        )
    }

    private func entryList(for section: ClipmanAppModel.Section) -> some View {
        let space = "history-" + section.rawValue
        let links = app.visibleLinkItems(in: section)
        let entries = app.visibleEntries(in: section)
        let rowIDs = section == .links ? links.map(\.id) : entries.map(\.Id)
        return RememberedList(
            coordinateSpace: space,
            rowIDs: rowIDs,
            savedAnchor: app.readingState.historyAnchors[section.rawValue],
            bottomRequest: bottomRequests[section, default: 0],
            remember: { app.readingState.historyAnchors[section.rawValue] = $0 },
            onRestore: { if section == app.selectedSection { restoreHistoryFocus() } }
        ) {
            if section == .links {
                if links.isEmpty {
                    Text("No links.")
                        .foregroundStyle(.secondary)
                }
                ForEach(links) { item in
                    HistoryRowFocus(
                        id: linkFocusID(item.id),
                        request: historyFocusRequest,
                        remember: rememberHistoryFocus
                    ) {
                        LinkHistoryRow(
                            item: item,
                            copyLinkNamesByDefault: app.settings.copyLinkNamesByDefault,
                            copy: { app.copyLink(item) },
                            copyLinkOnly: { app.copyLink(item, includeName: false) },
                            copyNameAndLink: { app.copyLink(item, includeName: true) },
                            open: { UIApplication.shared.open(item.url) },
                            view: { app.beginViewing(item.entry) },
                            edit: { app.beginEditing(item.entry) },
                            togglePinned: { app.togglePinned(item.entry) },
                            delete: { requestDelete(item.entry) },
                            useWebsiteTitle: { pendingWebsiteTitleItem = item }
                        )
                    }
                    .readingPositionRow(item.id, in: space)
                }
            } else {
                if entries.isEmpty {
                    Text("No entries.")
                        .foregroundStyle(.secondary)
                }
                ForEach(entries) { entry in
                    HistoryRowFocus(
                        id: entryFocusID(entry.Id),
                        request: historyFocusRequest,
                        remember: rememberHistoryFocus
                    ) {
                        HistoryEntryRow(
                            entry: entry,
                            actionOwnerID: ObjectIdentifier(app),
                            copyLinkNamesByDefault: app.settings.copyLinkNamesByDefault,
                            copy: { app.copy(entry) },
                            copyLinkOnly: {
                                guard let url = LinkExtractor.exactURL(in: entry) else { return }
                                app.copyLink(entry, url: url, includeName: false)
                            },
                            copyNameAndLink: {
                                guard let url = LinkExtractor.exactURL(in: entry) else { return }
                                app.copyLink(entry, url: url, includeName: true)
                            },
                            view: { app.beginViewing(entry) },
                            edit: { app.beginEditing(entry) },
                            togglePinned: { app.togglePinned(entry) },
                            delete: { requestDelete(entry) },
                            saveImageToPhotos: saveImageToPhotos,
                            shareImage: shareImage,
                            useWebsiteTitle: { url in
                                pendingWebsiteTitleItem = LinkExtractor.LinkItem(
                                    id: "\(entry.Id)-website-title",
                                    url: url,
                                    entry: entry
                                )
                            }
                        )
                        .equatable()
                    }
                    .readingPositionRow(entry.Id, in: space)
                }
            }
        }
    }

    private func rememberHistoryFocus(_ id: String) {
        app.readingState.historyFocusID = id
        if historyFocusRequest?.target == id { historyFocusRequest = nil }
    }

    private func requestDelete(_ entry: ClipEntry) {
        if app.settings.confirmDeletions {
            pendingDeleteEntry = entry
        } else {
            performDelete(entry)
        }
    }

    private func saveImageToPhotos(_ image: EmbeddedImage) {
        Task { @MainActor in
            app.setTransientStatus("Saving image to Photos.")
            do {
                try await EmbeddedImagePhotoLibrary.save(image)
                app.setTransientStatus("Image saved to Photos.")
            } catch {
                app.setTransientStatus("Image could not be saved to Photos: \(error.localizedDescription)")
            }
        }
    }

    private func shareImage(_ image: EmbeddedImage) {
        do {
            imageShareFile = try EmbeddedImageShareFile.create(for: image)
        } catch {
            app.setTransientStatus("Image could not be shared: \(error.localizedDescription)")
        }
    }

    private func performDelete(_ entry: ClipEntry) {
        let nextFocusID = focusTarget(afterDeleting: entry)
        guard app.delete(entry) != nil else { return }
        Task { @MainActor in
            await Task.yield()
            if let nextFocusID {
                historyFocusRequest = HistoryRowFocusRequest(target: nextFocusID)
            } else {
                statusIsFocused = true
            }
        }
    }

    private func focusTarget(afterDeleting entry: ClipEntry) -> String? {
        if app.selectedSection == .links {
            let items = app.visibleLinkItems(in: app.selectedSection)
            let removed = Set(items.filter { $0.entry.Id == entry.Id }.map(\.id))
            return HistoryDeletionFocusResolver.nextID(
                afterRemoving: removed,
                from: items.map(\.id)
            ).map(linkFocusID)
        }
        return HistoryDeletionFocusResolver.nextID(
            afterRemoving: [entry.Id],
            from: app.visibleEntries(in: app.selectedSection).map(\.Id)
        ).map(entryFocusID)
    }

    private func entryFocusID(_ entryID: String) -> String { "entry:\(entryID)" }
    private func linkFocusID(_ linkID: String) -> String { "link:\(linkID)" }

    private func scrollToBottom(proxy: ScrollViewProxy) {
        bottomRequests[app.selectedSection, default: 0] += 1
        if app.selectedSection == .links, let last = app.visibleLinkItems.last {
            UIAccessibility.post(notification: .layoutChanged, argument: last.accessibilityLabelText)
        } else if let last = app.visibleEntries.last {
            UIAccessibility.post(notification: .layoutChanged, argument: last.accessibilityLabelText)
        }
    }

    private func statusBar(proxy: ScrollViewProxy) -> some View {
        Button {
            scrollToBottom(proxy: proxy)
        } label: {
            Text(app.status)
                .font(.footnote)
                .frame(maxWidth: .infinity, alignment: .leading)
                .padding(.horizontal)
                .padding(.bottom, 4)
        }
        .buttonStyle(.plain)
        .accessibilityHint("Moves to the bottom of the current history list.")
        .accessibilityValue("Sort: \(app.settings.historySortMode.label)")
        .highPriorityGesture(
            LongPressGesture(minimumDuration: 0.6)
                .onEnded { _ in app.advanceHistorySortMode() }
        )
        .historySortAccessibilityActions { mode in
            app.setHistorySortMode(mode)
        }
        .accessibilityFocused($statusIsFocused)
    }
}

private enum HistoryMoreAction {
    case section(ClipmanAppModel.Section)
    case settings
}

struct HistoryMoreActionPresentation: Identifiable {
    let id = UUID()
    let sections: [ClipmanAppModel.Section]
}

enum HistoryMoreActionSections {
    static func available(
        from visibleSections: [ClipmanAppModel.Section],
        selected: ClipmanAppModel.Section
    ) -> [ClipmanAppModel.Section] {
        visibleSections.filter { $0 != selected }
    }
}

private struct HistoryMoreActionsSheet: View {
    let sections: [ClipmanAppModel.Section]
    let select: (HistoryMoreAction?) -> Void
    @AccessibilityFocusState private var focusedActionID: String?

    var body: some View {
        NavigationStack {
            List {
                ForEach(sections) { section in
                    Button("Switch to \(section.rawValue)") {
                        select(.section(section))
                    }
                    .accessibilityFocused($focusedActionID, equals: section.id)
                }
                Button("Settings") {
                    select(.settings)
                }
                .accessibilityFocused($focusedActionID, equals: "settings")
                Button("Close", role: .cancel) {
                    select(nil)
                }
                .accessibilityFocused($focusedActionID, equals: "close")
            }
            .navigationTitle("More")
            .onAppear {
                focusedActionID = sections.first?.id ?? "settings"
            }
        }
    }
}

enum HistoryDeletionFocusResolver {
    static func nextID(afterRemoving removedIDs: Set<String>, from orderedIDs: [String]) -> String? {
        let removedIndices = orderedIDs.indices.filter { removedIDs.contains(orderedIDs[$0]) }
        guard let firstRemoved = removedIndices.first, let lastRemoved = removedIndices.last else {
            return nil
        }
        if lastRemoved + 1 < orderedIDs.count,
           let next = orderedIDs[(lastRemoved + 1)...].first(where: { !removedIDs.contains($0) }) {
            return next
        }
        if firstRemoved > 0 {
            return orderedIDs[..<firstRemoved].reversed().first(where: { !removedIDs.contains($0) })
        }
        return nil
    }
}

private struct HistoryRowFocusRequest: Equatable {
    let id = UUID()
    let target: String
}

private struct HistoryRowFocus<Content: View>: View {
    let id: String
    let request: HistoryRowFocusRequest?
    let remember: (String) -> Void
    @ViewBuilder let content: () -> Content
    @AccessibilityFocusState private var isFocused: Bool

    var body: some View {
        content()
            .accessibilityFocused($isFocused)
            .onChange(of: isFocused) { focused in
                if focused { remember(id) }
            }
            .onChange(of: request) { _ in applyFocusRequest() }
            .onAppear(perform: applyFocusRequest)
    }

    private func applyFocusRequest() {
        // Native VoiceOver movement stays row-local; only explicit restoration requests fan out.
        guard request?.target == id else { return }
        isFocused = true
    }
}

private struct HistoryEntryRow: View, Equatable {
    let entry: ClipEntry
    let actionOwnerID: ObjectIdentifier
    let copyLinkNamesByDefault: Bool
    let copy: () -> Void
    let copyLinkOnly: () -> Void
    let copyNameAndLink: () -> Void
    let view: () -> Void
    let edit: () -> Void
    let togglePinned: () -> Void
    let delete: () -> Void
    let saveImageToPhotos: (EmbeddedImage) -> Void
    let shareImage: (EmbeddedImage) -> Void
    let useWebsiteTitle: (URL) -> Void

    nonisolated static func == (left: Self, right: Self) -> Bool {
        // Callbacks target this stable app instance and the compared entry; focus is owned outside this view.
        left.actionOwnerID == right.actionOwnerID
            && left.entry == right.entry
            && left.copyLinkNamesByDefault == right.copyLinkNamesByDefault
    }

    var body: some View {
        let embeddedImage = EmbeddedImageCodec.recognize(entry.RichText)
        let exactLinkURL = LinkExtractor.exactURL(in: entry)
        let links = exactLinkURL.map { [$0] }
            ?? (HistoryRowPreview.canInspectLinks(in: entry.Text) ? LinkExtractor.links(in: entry.Text) : [])
        let singleLink = links.count == 1 ? links[0] : nil
        let hasName = !entry.Name.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
        let hasNamedLink = exactLinkURL != nil && hasName
        let showsCopyLinkAlternative = hasNamedLink && copyLinkNamesByDefault
        let showsCopyNameAndLinkAlternative = hasNamedLink && !copyLinkNamesByDefault
        let httpURL = exactLinkURL.flatMap { url in
            ["http", "https"].contains(url.scheme?.lowercased() ?? "") ? url : nil
        }
        let websiteTitleURL = hasName ? nil : httpURL
        let preview = entry.historyPreview(embeddedImage: embeddedImage, exactHTTPURL: httpURL)
        return Button(action: copy) {
            EntryRow(displayText: preview.text, detailText: entry.detailText, pinned: entry.Pinned)
                .contentShape(Rectangle())
        }
            .buttonStyle(.plain)
            .swipeActions(edge: .trailing) {
                if let url = singleLink {
                    Button {
                        UIApplication.shared.open(url)
                    } label: {
                        Label("Open", systemImage: "safari")
                    }
                    .accessibilityLabel("Open link")
                }
                Button(action: view) {
                    Label("View", systemImage: "doc.text.magnifyingglass")
                }
                .accessibilityLabel("View entry")
                Button(action: edit) {
                    Label("Edit", systemImage: "pencil")
                }
                .accessibilityLabel("Edit entry")
                Button(action: togglePinned) {
                    Label(entry.Pinned ? "Unpin" : "Pin", systemImage: entry.Pinned ? "pin.slash" : "pin")
                }
                .accessibilityLabel(entry.Pinned ? "Unpin entry" : "Pin entry")
                Button(role: .destructive, action: delete) {
                    Label("Delete", systemImage: "trash")
                }
                .accessibilityLabel("Delete entry")
                if let embeddedImage {
                    ForEach(EmbeddedImageHistoryActionPolicy.actions(for: embeddedImage), id: \.self) { action in
                        Button {
                            performImageAction(action, image: embeddedImage)
                        } label: {
                            Label(action.label, systemImage: action.systemImage)
                        }
                        .accessibilityLabel(action.label)
                    }
                }
            }
            .accessibilityElement(children: .ignore)
            .accessibilityLabel(entry.accessibilityLabelText(preview: preview))
            .accessibilityHint("Double tap to copy to clipboard.")
            .accessibilityAddTraits(.isButton)
            .accessibilityAction(.default, copy)
            .namedLinkAccessibilityAction(enabled: showsCopyLinkAlternative, label: "Copy Link", action: copyLinkOnly)
            .namedLinkAccessibilityAction(enabled: showsCopyNameAndLinkAlternative, action: copyNameAndLink)
            .websiteTitleAccessibilityAction(enabled: websiteTitleURL != nil) {
                if let websiteTitleURL { useWebsiteTitle(websiteTitleURL) }
            }
            .contextMenu {
                if exactLinkURL != nil {
                    if showsCopyLinkAlternative {
                        Button("Copy Link", action: copyLinkOnly)
                    }
                    if showsCopyNameAndLinkAlternative {
                        Button("Copy Name and Link", action: copyNameAndLink)
                    }
                } else {
                    Button("Copy", action: copy)
                }
                if let url = singleLink {
                    Button("Open Link") { UIApplication.shared.open(url) }
                }
                Button("View", action: view)
                Button("Edit", action: edit)
                if let websiteTitleURL {
                    Button("Use Website Title as Name") { useWebsiteTitle(websiteTitleURL) }
                }
                Button(entry.Pinned ? "Unpin" : "Pin", action: togglePinned)
                Button("Delete", role: .destructive, action: delete)
                if let embeddedImage {
                    ForEach(EmbeddedImageHistoryActionPolicy.actions(for: embeddedImage), id: \.self) { action in
                        Button(action.label) { performImageAction(action, image: embeddedImage) }
                    }
                }
            }
    }

    private func performImageAction(_ action: EmbeddedImageHistoryAction, image: EmbeddedImage) {
        switch action {
        case .saveToPhotos:
            saveImageToPhotos(image)
        case .share:
            shareImage(image)
        }
    }
}

private struct LinkHistoryRow: View {
    let item: LinkExtractor.LinkItem
    let copyLinkNamesByDefault: Bool
    let copy: () -> Void
    let copyLinkOnly: () -> Void
    let copyNameAndLink: () -> Void
    let open: () -> Void
    let view: () -> Void
    let edit: () -> Void
    let togglePinned: () -> Void
    let delete: () -> Void
    let useWebsiteTitle: () -> Void

    private var canUseWebsiteTitle: Bool {
        return item.entry.Name.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
            && LinkExtractor.isExactWebsiteTitleTarget(item.entry, matching: item.url)
    }

    private var hasName: Bool {
        !item.entry.Name.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
    }

    private var showsCopyLinkAlternative: Bool {
        hasName && copyLinkNamesByDefault
    }

    private var showsCopyNameAndLinkAlternative: Bool {
        hasName && !copyLinkNamesByDefault
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            Text(item.displayText)
                .lineLimit(2)
            if !item.entry.Group.isEmpty || !item.entry.SourceMachine.isEmpty {
                Text(item.entry.detailText)
                    .font(.caption)
                    .foregroundStyle(.secondary)
                    .lineLimit(1)
            }
        }
        .padding(.vertical, 4)
        .contentShape(Rectangle())
        .onTapGesture(perform: copy)
        .swipeActions(edge: .trailing) {
            Button(action: open) {
                Label("Open", systemImage: "safari")
            }
            .accessibilityLabel("Open link")
            Button(action: view) {
                Label("View", systemImage: "doc.text.magnifyingglass")
            }
            .accessibilityLabel("View entry")
            Button(action: edit) {
                Label("Edit", systemImage: "pencil")
            }
            .accessibilityLabel("Edit entry")
            Button(action: togglePinned) {
                Label(item.entry.Pinned ? "Unpin" : "Pin", systemImage: item.entry.Pinned ? "pin.slash" : "pin")
            }
            .accessibilityLabel(item.entry.Pinned ? "Unpin entry" : "Pin entry")
            Button(role: .destructive, action: delete) {
                Label("Delete", systemImage: "trash")
            }
            .accessibilityLabel("Delete entry")
        }
        .accessibilityElement(children: .ignore)
        .accessibilityLabel(item.accessibilityLabelText)
        .accessibilityHint("Double tap to copy link to clipboard.")
        .accessibilityAddTraits(.isButton)
        .namedLinkAccessibilityAction(enabled: showsCopyLinkAlternative, label: "Copy Link", action: copyLinkOnly)
        .namedLinkAccessibilityAction(enabled: showsCopyNameAndLinkAlternative, action: copyNameAndLink)
        .websiteTitleAccessibilityAction(enabled: canUseWebsiteTitle, action: useWebsiteTitle)
        .contextMenu {
            if showsCopyLinkAlternative {
                Button("Copy Link", action: copyLinkOnly)
            }
            if showsCopyNameAndLinkAlternative {
                Button("Copy Name and Link", action: copyNameAndLink)
            }
            Button("Open Link", action: open)
            Button("View", action: view)
            Button("Edit", action: edit)
            if canUseWebsiteTitle {
                Button("Use Website Title as Name", action: useWebsiteTitle)
            }
            Button(item.entry.Pinned ? "Unpin" : "Pin", action: togglePinned)
            Button("Delete", role: .destructive, action: delete)
        }
    }
}

private extension View {
    @ViewBuilder
    func namedLinkAccessibilityAction(
        enabled: Bool,
        label: String = "Copy Name and Link",
        action: @escaping () -> Void
    ) -> some View {
        if enabled {
            accessibilityAction(named: label, action)
        } else {
            self
        }
    }

    @ViewBuilder
    func websiteTitleAccessibilityAction(enabled: Bool, action: @escaping () -> Void) -> some View {
        if enabled {
            accessibilityAction(named: "Use Website Title as Name", action)
        } else {
            self
        }
    }

    func historySortAccessibilityActions(
        setSort: @escaping (HistorySortMode) -> Void
    ) -> some View {
        accessibilityAction(named: HistorySortAccessibilityOrder.sourceModifierModes[0].accessibilityActionLabel) {
            setSort(HistorySortAccessibilityOrder.sourceModifierModes[0])
        }
        .accessibilityAction(named: HistorySortAccessibilityOrder.sourceModifierModes[1].accessibilityActionLabel) {
            setSort(HistorySortAccessibilityOrder.sourceModifierModes[1])
        }
        .accessibilityAction(named: HistorySortAccessibilityOrder.sourceModifierModes[2].accessibilityActionLabel) {
            setSort(HistorySortAccessibilityOrder.sourceModifierModes[2])
        }
        .accessibilityAction(named: HistorySortAccessibilityOrder.sourceModifierModes[3].accessibilityActionLabel) {
            setSort(HistorySortAccessibilityOrder.sourceModifierModes[3])
        }
    }
}

private struct EntryRow: View {
    let displayText: String
    let detailText: String
    let pinned: Bool

    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            HStack {
                if pinned {
                    Text("Pinned")
                        .font(.caption)
                        .bold()
                }
                Text(displayText)
                    .lineLimit(2)
            }
            if !detailText.isEmpty {
                Text(detailText)
                    .font(.caption)
                    .foregroundStyle(.secondary)
                    .lineLimit(1)
            }
        }
        .padding(.vertical, 4)
    }
}

private struct HistoryFilterChooser: View {
    @EnvironmentObject private var app: ClipmanAppModel
    @Environment(\.dismiss) private var dismiss
    @AccessibilityFocusState private var focusedFilterID: String?

    var body: some View {
        NavigationStack {
            ScrollViewReader { proxy in
                List {
                    filterButton(.all)
                    if !app.groups.isEmpty {
                        Section("Groups") {
                            ForEach(app.groups, id: \.self) { group in
                                filterButton(.init(kind: .group, value: group))
                            }
                        }
                    }
                    if !app.devices.isEmpty {
                        Section("Devices") {
                            ForEach(app.devices, id: \.self) { device in
                                filterButton(.init(kind: .device, value: device))
                            }
                        }
                    }
                }
                .navigationTitle("History Filter")
                .toolbar {
                    ToolbarItem(placement: .cancellationAction) {
                        Button("Cancel") { dismiss() }
                    }
                }
                .onAppear {
                    let selectedID = normalizedCurrentFilter.id
                    DispatchQueue.main.async {
                        proxy.scrollTo(selectedID, anchor: .center)
                        focusedFilterID = selectedID
                    }
                }
            }
        }
    }

    @ViewBuilder
    private func filterButton(_ filter: ClipmanAppModel.HistoryFilter) -> some View {
        Button {
            app.historyFilter = filter
            dismiss()
        } label: {
            HStack {
                Text(filter.value.isEmpty ? "All" : filter.value)
                Spacer()
                if isSelected(filter) {
                    Image(systemName: "checkmark")
                }
            }
        }
        .id(filter.id)
        .accessibilityValue(isSelected(filter) ? "Selected" : "")
        .accessibilityFocused($focusedFilterID, equals: filter.id)
    }

    private var normalizedCurrentFilter: ClipmanAppModel.HistoryFilter {
        switch app.historyFilter.kind {
        case .all:
            return .all
        case .group:
            let value = app.groups.first { $0.caseInsensitiveCompare(app.historyFilter.value) == .orderedSame }
            return value.map { .init(kind: .group, value: $0) } ?? .all
        case .device:
            let value = app.devices.first { $0.caseInsensitiveCompare(app.historyFilter.value) == .orderedSame }
            return value.map { .init(kind: .device, value: $0) } ?? .all
        }
    }

    private func isSelected(_ filter: ClipmanAppModel.HistoryFilter) -> Bool {
        filter.kind == app.historyFilter.kind &&
            filter.value.caseInsensitiveCompare(app.historyFilter.value) == .orderedSame
    }
}

extension ClipEntry {
    var historyPreview: HistoryRowPreview.Value {
        historyPreview(
            embeddedImage: EmbeddedImageCodec.recognize(RichText),
            exactHTTPURL: LinkExtractor.exactHTTPURL(in: self)
        )
    }

    fileprivate func historyPreview(embeddedImage: EmbeddedImage?, exactHTTPURL: URL?) -> HistoryRowPreview.Value {
        let name = HistoryRowPreview.metadata(Name)
        if let image = embeddedImage {
            return HistoryRowPreview.make(
                name.isEmpty ? EmbeddedImageCodec.displayText(filename: image.filename) : name,
                sourceWasTruncated: HistoryRowPreview.exceedsMetadataLimit(Name)
            )
        }
        if let url = exactHTTPURL {
            return HistoryRowPreview.make(
                LinkDisplay.rowText(for: url, name: name),
                sourceWasTruncated: HistoryRowPreview.exceedsMetadataLimit(Name)
            )
        }
        if !name.isEmpty {
            return HistoryRowPreview.joined(
                name: name,
                nameWasTruncated: HistoryRowPreview.exceedsMetadataLimit(Name),
                text: Text
            )
        }
        return HistoryRowPreview.make(Text)
    }

    var displayText: String {
        historyPreview.text
    }

    var detailText: String {
        [
            Group.isEmpty ? nil : "Group: \(HistoryRowPreview.metadata(Group))",
            SourceMachine.isEmpty ? nil : "Device: \(HistoryRowPreview.metadata(SourceMachine))"
        ]
        .compactMap { $0 }
        .joined(separator: "; ")
    }

    var accessibilityLabelText: String {
        accessibilityLabelText(preview: historyPreview)
    }

    fileprivate func accessibilityLabelText(preview: HistoryRowPreview.Value) -> String {
        [
            Pinned ? "Pinned" : nil,
            preview.text,
            preview.wasTruncated ? "Preview truncated" : nil,
            Group.isEmpty ? nil : "Group: \(HistoryRowPreview.metadata(Group))",
            SourceMachine.isEmpty ? nil : "Device: \(HistoryRowPreview.metadata(SourceMachine))"
        ]
        .compactMap { $0 }
        .joined(separator: "; ")
    }
}

private extension LinkExtractor.LinkItem {
    var displayText: String {
        HistoryRowPreview.make(
            LinkDisplay.rowText(for: url, name: HistoryRowPreview.metadata(entry.Name)),
            sourceWasTruncated: HistoryRowPreview.exceedsMetadataLimit(entry.Name)
        ).text
    }

    var accessibilityLabelText: String {
        [
            entry.Pinned ? "Pinned" : nil,
            displayText,
            HistoryRowPreview.exceedsMetadataLimit(entry.Name) ? "Preview truncated" : nil,
            entry.Group.isEmpty ? nil : "Group: \(HistoryRowPreview.metadata(entry.Group))",
            entry.SourceMachine.isEmpty ? nil : "Device: \(HistoryRowPreview.metadata(entry.SourceMachine))"
        ]
        .compactMap { $0 }
        .joined(separator: "; ")
    }
}

enum HistoryRowPreview {
    static let maximumScalars = 240
    static let maximumMetadataScalars = 80
    static let maximumLinkInspectionScalars = 16_384

    struct Value: Equatable {
        let text: String
        let wasTruncated: Bool
    }

    static func make(_ value: String, sourceWasTruncated: Bool = false) -> Value {
        clipped(value, maximumScalars: maximumScalars, sourceWasTruncated: sourceWasTruncated)
    }

    static func joined(name: String, nameWasTruncated: Bool, text: String) -> Value {
        let availableTextScalars = max(0, maximumScalars - name.unicodeScalars.count - 2)
        let textPreview = clipped(text, maximumScalars: availableTextScalars)
        return Value(
            text: name + ": " + textPreview.text,
            wasTruncated: nameWasTruncated || textPreview.wasTruncated
        )
    }

    static func metadata(_ value: String) -> String {
        LinkPresentationSafety.cleanedText(value, maximumScalars: maximumMetadataScalars)
    }

    static func exceedsMetadataLimit(_ value: String) -> Bool {
        value.unicodeScalars.prefix(maximumMetadataScalars + 1).count > maximumMetadataScalars
    }

    static func canInspectLinks(in value: String) -> Bool {
        value.unicodeScalars.prefix(maximumLinkInspectionScalars + 1).count <= maximumLinkInspectionScalars
    }

    private static func clipped(
        _ value: String,
        maximumScalars: Int,
        sourceWasTruncated: Bool = false
    ) -> Value {
        let safeMaximum = max(0, maximumScalars)
        let prefix = value.unicodeScalars.prefix(safeMaximum + 1)
        let truncated = sourceWasTruncated || prefix.count > safeMaximum
        let visibleScalars = prefix.prefix(safeMaximum)
        return Value(
            text: String(visibleScalars) + (truncated ? "..." : ""),
            wasTruncated: truncated
        )
    }
}

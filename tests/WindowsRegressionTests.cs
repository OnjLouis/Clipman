using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Clipman.Tests
{
    internal static class WindowsRegressionTests
    {
        private static int failures;

        private const string SharedRestartProbeFile = "shared-restart-probe.txt";

        [STAThread]
        private static int Main(string[] args)
        {
            if (args.SequenceEqual(new[] { "--test-history-writes" }))
            {
                Run("History transformations save in the background", HistoryTransformationsSaveInBackground);
                Run("changing a group lets Escape close History before the save", ChangingGroupSavesInBackground);
                Run("file history deletion lets Escape close History before the save", FileHistoryDeletionSavesInBackground);
                return failures == 0 ? 0 : 1;
            }
            if (args.SequenceEqual(new[] { "--test-history-push" }))
            {
                Run("history push lets Escape close the window while saving", HistoryPushLetsEscapeCloseWhileSaving);
                return failures == 0 ? 0 : 1;
            }
            var probePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, SharedRestartProbeFile);
            if (File.Exists(probePath))
            {
                using (var current = System.Diagnostics.Process.GetCurrentProcess())
                {
                    File.WriteAllLines(probePath + ".pending", new[] { current.Id.ToString() }.Concat(args));
                    File.Move(probePath + ".pending", probePath + ".result");
                }
                return 0;
            }
            Run("a timed-out shared update restarts only the unchanged executable", TimedOutSharedUpdateRestartsPreviousBuild);
            Run("BBC tracking cleanup preserves other parameters", BbcTrackingCleanupPreservesOtherParameters);
            if (args.SequenceEqual(new[] { "--test-update-and-tracking" }))
            {
                return failures == 0 ? 0 : 1;
            }
            Run("multi-copy marks selected entries with one save", MultiCopyMarksEntriesWithOneSave);
            Run("queued copy timestamps flush to the correct history", QueuedCopyTimestampsFlushToTheCorrectHistory);
            Run("clearing shared history prevents a stale device from bringing it back", ClearHistorySurvivesStaleDevice);
            Run("merge timing retains the original clipboard notification time", MergeTimingRetainsNotificationTime);
            Run("native queued copies retain merge timing through a stalled UI", NativeQueuedCopiesRetainMergeTiming);
            Run("routine website-title diagnostics stay bounded and private", WebsiteTitleDiagnosticsStayBounded);
            Run("server-cache startup requests an unremembered password", ServerCacheStartupRequestsPassword);
            Run("startup unlock preserves the remember-password choice", StartupUnlockPreservesRememberChoice);
            Run("startup unlock cancellation preserves settings and history", StartupUnlockCancellationPreservesData);
            Run("startup unlock retries without saving an incorrect password", StartupUnlockRetriesIncorrectPassword);
            Run("startup unlock covers imported and auxiliary histories", StartupUnlockCoversSeedAndAuxiliaryHistory);
            Run("an existing cache takes precedence over an unused seed", StartupUnlockIgnoresUnusedSeed);
            Run("quoted data paths and remembered passwords survive restart", QuotedDataPathSurvivesRestart);
            Run("selecting the current custom folder does not switch to portable storage", CustomFolderIsNotPortableDefault);
            Run("unavailable custom settings do not get replaced by defaults", MissingCustomSettingsDoNotResetPreferences);
            Run("plain F1 is never captured as a global hotkey", PlainF1IsNeverCaptured);
            Run("registered shortcuts record into the focused editor", RegisteredShortcutsRecordIntoFocusedEditor);
            Run("context help preserves explanations without private values", ContextHelpPreservesExplanations);
            Run("desktop dialog controls have tailored context help", PreferencesHaveContextHelp);
            Run("Quick Clip restores one existing draft", QuickClipRestoresOneExistingDraft);
            Run("Quick Clip saves and cancels its modeless draft", QuickClipSavesAndCancelsDraft);
            Run("database container caps are aligned", DatabaseContainerCapsAreAligned);
            Run("server polls cannot overlap and respect failure backoff", ServerPollSchedulingIsBounded);
            Run("brief server poll timeouts do not report storage unavailable", TransientServerPollFailuresAreQuiet);
            Run("history status respects transient server grace", HistoryStatusRespectsTransientServerGrace);
            Run("metadata success cannot mask failed downloads", MetadataSuccessCannotMaskFailedDownloads);
            Run("storage retries contain network failures", StorageRetriesContainNetworkFailures);
            Run("storage recovery publishes availability transitions", StorageRecoveryPublishesAvailabilityTransitions);
            Run("failed server uploads recover and refresh storage state", FailedServerUploadsRecoverAndRefreshStorageState);
            Run("existing instances have a dedicated recovery signal", ExistingInstancesHaveRecoverySignal);
            Run("paste input keeps Control active through V", PasteInputKeepsControlActiveThroughV);
            Run("bounded exact reads handle partial streams", BoundedExactReadsHandlePartialStreams);
            Run("encrypted database round trip", EncryptedDatabaseRoundTrip);
            Run("URL length is bounded before presentation or fetch", UrlLengthIsBounded);
            Run("Open Link accepts only standalone web links", OpenLinkAcceptsOnlyStandaloneWebLinks);
            Run("F4 accepts keyboard actions on selected preview text", EntryPreviewHandlesSelectionShortcuts);
            Run("clipboard text fields leave word navigation to Windows", ClipboardTextFieldsUseNativeWordNavigation);
            Run("URL-only clipboard items are imported as links", UrlOnlyClipboardItemsAreImportedAsLinks);
            Run("URL labels accept characters that are illegal in Windows paths", UrlLabelsAcceptWindowsPathCharacters);
            Run("website title safety distinguishes readable slugs from capability tokens", WebsiteTitleSafetyDistinguishesReadableSlugs);
            Run("explicit website title requests allow sensitive-looking public links", ExplicitWebsiteTitleRequestsAllowSensitiveLookingPublicLinks);
            Run("download links provide a persistent fallback name", DownloadLinksProvidePersistentFallbackName);
            Run("link labels remove unsafe Unicode categories", LinkLabelsRemoveUnsafeUnicode);
            Run("runtime logs rotate with a bounded generation count", RuntimeLogsRotateWithBoundedGenerations);
            Run("the updater selects the Windows package when a release has several ZIP assets", UpdaterSelectsWindowsPackageFromMixedReleaseAssets);
            Run("the updater skips newer releases without a Windows package", UpdaterSkipsReleasesWithoutWindowsPackage);
            Run("Windows update signatures bind the package bytes and version", WindowsUpdateSignaturesBindPackageAndVersion);
            Run("the Windows updater restores old resources after replacement fails", WindowsUpdateRestoresPreviousFiles);
            Run("image preview is keyboard focusable and accessible", ImagePreviewIsKeyboardFocusable);
            Run("image viewers preserve bytes, dates and history", ImageViewerFilesPreserveHistory);
            Run("embedded image clipboard includes an Explorer file drop", EmbeddedImageClipboardIncludesExplorerFileDrop);
            Run("embedded image properties preserve image content", EmbeddedImagePropertiesPreserveImageContent);
            Run("embedded image file-drop cache cleanup is bounded", EmbeddedImageFileDropCacheCleanupIsBounded);
            Run("copied image files use the bounded Rich Text image path", CopiedImageFilesUseBoundedRichTextPath);
            Run("Quick Paste snapshots avoid opaque OLE clipboard formats", QuickPasteSnapshotAvoidsOpaqueOleFormats);
            Run("Quick Paste can defer lookups while history storage is busy", QuickPasteCanDeferBusyHistoryLookups);
            Run("single-modifier hotkey warning preference defaults and round trips", SingleModifierHotkeyWarningPreferenceDefaultsAndRoundTrips);
            Run("Quick Clip settings and manual entries round trip", QuickClipSettingsAndManualEntriesRoundTrip);
            Run("startup capture preserves existing clip ownership", StartupCapturePreservesExistingClipOwnership);
            Run("filtered pinned links move within the visible section", FilteredPinnedLinksMoveWithinVisibleSection);
            Run("entry editors reserve Enter for multiline text", EntryEditorsReserveEnterForMultilineText);
            Run("history window constructs before an entry is selected", HistoryWindowConstructsWithoutSelection);
            Run("history explanations are reserved for F1 help", HistoryExplanationsAreReservedForHelp);
            Run("unchanged history reloads keep native rows stable", UnchangedHistoryReloadsKeepNativeRowsStable);
            Run("deleting history rows preserves surviving native rows", DeletingHistoryRowsPreservesSurvivingNativeRows);
            Run("confirmed deletion returns before storage can finish", ConfirmedDeletionReturnsBeforeStorageCanFinish);
            Run("history push lets Escape close the window while saving", HistoryPushLetsEscapeCloseWhileSaving);
            Run("History transformations save in the background", HistoryTransformationsSaveInBackground);
            Run("changing a group lets Escape close History before the save", ChangingGroupSavesInBackground);
            Run("file history deletion lets Escape close History before the save", FileHistoryDeletionSavesInBackground);
            Run("history writes keep their order after a failure", HistoryWritesKeepOrderAfterFailure);
            Run("history moves queue behind storage and keep keyboard selection", HistoryMovesQueueBehindStorage);
            Run("name and content copy formatting is deterministic", NameAndContentCopyFormattingIsDeterministic);
            Run("multiple-entry separators are configurable", MultipleEntrySeparatorsAreConfigurable);
            Run("bursts of Windows clipboard notifications settle on the newest sequence", ClipboardNotificationsSettleOnNewestSequence);
            Run("duplicate Windows clipboard notifications are processed once", ClipboardNotificationStateRejectsDuplicateWindowsNotifications);
            Run("internal clipboard suppression cannot swallow a later external copy", InternalClipboardSuppressionDoesNotLeak);
            Run("application-specific clipboard compatibility is centralised", ClipboardApplicationCompatibilityIsCentralised);
            Run("clipboard flood protection is source-specific and recovers", ClipboardFloodProtectionIsSourceSpecificAndRecovers);
            Run("ClipMerge requires a deliberate matching second clipboard event", ClipMergeRequiresMatchingSecondEvent);
            Run("ClipMerge coalesces duplicates and rejects stale cut sources", ClipMergeCoalescesDuplicatesAndRejectsStaleCuts);
            Run("ClipMerge rejects mixed and mismatched file operations", ClipMergeRejectsUnsafeCombinations);
            Run("ClipMerge settings are conservative", ClipMergeSettingsAreConservative);
            Run("ClipMerge replaces partial entries without modifying pins", ClipMergePreservesPinnedEntriesAndRemovesPartials);
            Run("ClipMerge combines file events without retaining a partial", ClipMergeCombinesFileEvents);
            Run("shared executable updates require install-local settings", SharedExecutableUpdatesRequireInstallLocalSettings);
            Run("command-line history operations use the active storage database", CommandLineHistoryOperationsUseActiveStorageDatabase);
            Run("Send To accepts known extensionless text files", SendToAcceptsKnownExtensionlessTextFiles);
            Run("running history reloads explicit external changes", RunningHistoryReloadsExplicitExternalChanges);
            Run("command-line entries retain the configured device identity", CommandLineEntriesRetainConfiguredDeviceIdentity);
            Run("command-line clipboard handoff is exact, consumable, and bounded", CommandLineClipboardHandoffIsBounded);
            Run("channel identity matches the cross-client fixture", ChannelIdentityMatchesCrossClientFixture);
            Run("the go sync rules fixture corpus decodes into the expected view", GoSyncRulesFixtureCorpusDecodesIntoExpectedView);
            Run("sync rule channel keys follow the normalized grammar", SyncRuleChannelKeyGrammar);
            Run("sync rule routing honors first-match and AND semantics", SyncRuleRoutingFirstMatchAndAndSemantics);
            Run("sync rule subscriptions resolve per device", SyncRuleSubscriptions);
            Run("sync rules document round trips through JSON", SyncRulesDocumentJsonRoundTrip);
            Run("sync rules documents merge with last-writer-wins", SyncRulesMergeDocumentsLastWriterWins);
            Run("equal sync rules retain the downloaded server revision", EqualSyncRulesRetainDownloadedRevision);
            Run("future sync rules documents are read-only and parsed leniently", SyncRulesLenientParsingAndReadOnlyDocuments);
            Run("sync rules route entries into channel files on save", RulesRouteEntriesIntoChannelFilesOnSave);
            Run("sync rules disabled keeps a single database file", RulesDisabledKeepsSingleDatabaseFile);
            Run("a group change relocates an entry between channel files", GroupChangeRelocatesEntryBetweenChannelFiles);
            Run("cross-channel tombstones suppress only matching text", CrossChannelTombstonesSuppressOnlyMatchingText);
            Run("newer entries survive stale relocation markers", NewerEntriesSurviveStaleRelocationMarkers);
            Run("duplicate text converges on one stable identity", DuplicateTextConvergesOnStableIdentity);
            Run("unsubscribed channel files are not loaded into the view", UnsubscribedChannelFileIsNotLoadedIntoView);
            Run("new channel entries stay at the end of manual order", NewChannelEntriesStayAtEndOfManualOrder);
            Run("dirty hashes skip rewriting untouched channel files", DirtyHashSkipsRewritingUntouchedChannelFiles);
            Run("unchanged server downloads do not rewrite channel caches", UnchangedServerDownloadsDoNotRewriteChannelCaches);
            Run("relocations write the target file before the source", RelocationWritesTargetFileBeforeSource);
            Run("sync rules round trip through the store", SyncRulesRoundTripThroughStore);
            Run("routing stops at the first matching route even when unresolvable", RouteStopsAtUnresolvableFirstMatch);
            Run("read-only rules never relocate resident entries", ReadOnlyRulesNeverRelocateResidentEntries);
            Run("channel conflict copies are merged into the channel file", ChannelConflictCopiesAreMergedIntoTheChannelFile);
            Run("a channel file is never consumed as another channel's conflict copy", ChannelFilesAreNeverConsumedAsConflictCopies);
            Run("removing a channel relocates its entries first", RemovingAChannelRelocatesItsEntries);
            Run("removing a channel this device cannot see is refused", RemovingAChannelThisDeviceCannotSeeIsRefused);
            Run("a folded-storage-name collision loads but cannot be saved", FoldedStorageNameCollisionLoadsButCannotBeSaved);
            Run("sync rule summary text is stable", SyncRuleSummaryTextIsStable);

            Console.WriteLine(failures == 0 ? "All Windows regression tests passed." : failures + " Windows regression test(s) failed.");
            return failures == 0 ? 0 : 1;
        }

        private static void MultiCopyMarksEntriesWithOneSave()
        {
            const string password = "synthetic multi-copy password";
            var directory = Path.Combine(Path.GetTempPath(), "ClipmanMultiCopy-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var seed = new ClipDatabase();
                for (var index = 0; index < 4; index++)
                    seed.Entries.Add(new ClipEntry { Text = "Synthetic selection " + index, LastUsedUnixMs = 1 });
                var path = Path.Combine(directory, "history.clipdb");
                ClipDatabaseFile.SaveAtomic(path, seed, password);
                using (var server = new RecoveringStorageServer(File.ReadAllBytes(path)))
                using (var store = new ClipStore(path, password, "Synthetic device"))
                {
                    store.ConfigureServerStorage(true, server.Url, "test-token", string.Empty, string.Empty);
                    Assert(WaitUntil(() => store.GetServerSyncStatus().LastSuccessUnixMs > 0, 5000), "Initial fixture sync failed.");
                    var before = server.SuccessfulUploads;
                    var timer = System.Diagnostics.Stopwatch.StartNew();
                    var ids = seed.Entries.Select(entry => entry.Id).ToArray();
                    store.MarkUsedMany(ids.Concat(new[] { ids[0], "missing", null }));
                    timer.Stop();
                    Console.WriteLine("Multi-copy fixture: " + (server.SuccessfulUploads - before) + " uploads, " + timer.ElapsedMilliseconds + " ms.");
                    Assert(server.SuccessfulUploads == before + 1, "One copy rewrote and uploaded the database once per selected entry.");
                    var saved = ClipDatabaseFile.Load(path, password);
                    Assert(saved.Entries.All(entry => entry.LastUsedUnixMs > 1), "Some selected timestamps were not persisted.");
                    Assert(saved.Entries.Select(entry => entry.LastUsedUnixMs).Distinct().Count() == 1, "One selection received inconsistent timestamps.");
                    store.MarkUsedMany(new[] { "missing", (string)null });
                    Assert(server.SuccessfulUploads == before + 1, "Missing IDs caused an unnecessary save.");
                }
            }
            finally { Directory.Delete(directory, true); }
        }

        private static void MergeTimingRetainsNotificationTime()
        {
            var observe = typeof(ClipboardNotificationState).GetMethod("Observe", new[] { typeof(uint), typeof(long?) });
            var take = typeof(ClipboardNotificationState).GetMethod("TakePending", new[] { typeof(long?).MakeByRefType() });
            Assert(observe != null && take != null, "Clipboard notifications discard their original timing before capture.");
            var state = new ClipboardNotificationState();
            var detector = new ClipMergeDetector();
            var first = Observation(ClipMergeKind.Text, "test 1", "notepad2", "", "base");
            first.ChangeIdentifier = 1;
            detector.Observe(first, 1000, true, 500, false);
            for (var index = 0; index < 2; index++)
            {
                observe.Invoke(state, new object[] { (uint)(index + 2), (long?)(2000 + index * 150) });
                observe.Invoke(state, new object[] { (uint)(index + 2), (long?)(2100 + index * 150) });
                var args = new object[] { null };
                var sequence = (uint)take.Invoke(state, args);
                Assert((long?)args[0] == 2000 + index * 150, "Duplicate notifications moved the original timestamp.");
                var incoming = Observation(ClipMergeKind.Text, "test 2", "notepad2", "", "next");
                incoming.ChangeIdentifier = sequence;
                var result = detector.Observe(incoming, (long)args[0], true, 500, false);
                Assert(result.ShouldMerge == (index == 1), "Delayed processing changed the deliberate double-copy decision.");
            }
            var empty = new object[] { null };
            Assert((uint)take.Invoke(state, empty) == 0 && empty[0] == null, "A consumed timestamp was replayed.");
            observe.Invoke(state, new object[] { (uint)9, (long?)3000 });
            observe.Invoke(state, new object[] { (uint)10, (long?)3100 });
            var newest = new object[] { null };
            Assert((uint)take.Invoke(state, newest) == 10 && (long?)newest[0] == 3100, "New clipboard content inherited an older event time.");
            Assert(ClipboardNotificationState.MessageObservedMilliseconds(unchecked((int)0xfffffff0), 0x20, 1000) == 952,
                "The notification timestamp failed across native tick wraparound.");
            Assert(ClipboardNotificationState.MessageObservedMilliseconds(int.MaxValue - 10, int.MinValue + 9, 1000) == 980,
                "The notification timestamp failed across the signed native tick boundary.");
        }

        private static void NativeQueuedCopiesRetainMergeTiming()
        {
            using (var window = new QueuedCopyTimingWindow())
            {
                var sender = new Thread(() =>
                {
                    if (!window.FirstReceived.WaitOne(3000)) return;
                    Thread.Sleep(100);
                    QueuedCopyTimingWindow.PostMessage(window.Handle, QueuedCopyTimingWindow.CopyMessage, new IntPtr(3), IntPtr.Zero);
                }) { IsBackground = true };
                sender.Start();
                try
                {
                    Assert(QueuedCopyTimingWindow.PostMessage(window.Handle, QueuedCopyTimingWindow.CopyMessage, new IntPtr(2), IntPtr.Zero), "Could not post the test copy notification.");
                    Assert(WaitUntil(() => { Application.DoEvents(); return window.Complete; }, 5000), "The queued second copy was not dispatched.");
                    Assert(window.Merged, "A timely second copy missed the merge window because the first save blocked the UI.");
                    Assert(!window.MergedUsingProcessingClock, "The fixture did not reproduce the old processing-time failure.");
                    Assert(window.ProcessingDelay >= 600, "The fixture did not actually delay the second copy.");
                }
                finally
                {
                    window.FirstReceived.Set();
                    Assert(sender.Join(4000), "The notification fixture thread did not exit.");
                }
            }
        }

        private sealed class QueuedCopyTimingWindow : NativeWindow, IDisposable
        {
            public const int CopyMessage = 0x8001;
            public readonly ManualResetEvent FirstReceived = new ManualResetEvent(false);
            private readonly ClipMergeDetector detector = new ClipMergeDetector();
            private readonly ClipMergeDetector processingClockDetector = new ClipMergeDetector();
            public bool Complete;
            public bool Merged;
            public bool MergedUsingProcessingClock;
            public long ProcessingDelay;

            public QueuedCopyTimingWindow()
            {
                CreateHandle(new CreateParams { Parent = new IntPtr(-3) });
                var first = Observation(ClipMergeKind.Text, "test 1", "notepad2", "", "base");
                first.ChangeIdentifier = 1;
                var now = ClipboardFloodGuard.MonotonicMilliseconds();
                detector.Observe(first, now, true, 500, false);
                processingClockDetector.Observe(first, now, true, 500, false);
            }

            [System.Runtime.InteropServices.DllImport("user32.dll")]
            public static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

            protected override void WndProc(ref Message message)
            {
                if (message.Msg != CopyMessage) { base.WndProc(ref message); return; }
                var now = ClipboardFloodGuard.MonotonicMilliseconds();
                var observed = ClipboardNotificationState.MessageObservedMilliseconds(NativeMethods.GetMessageTime(), Environment.TickCount, now);
                var incoming = Observation(ClipMergeKind.Text, "test 2", "notepad2", "", "next");
                incoming.ChangeIdentifier = (uint)message.WParam.ToInt32();
                var decision = detector.Observe(incoming, observed, true, 500, false);
                var oldDecision = processingClockDetector.Observe(incoming, now, true, 500, false);
                if (incoming.ChangeIdentifier == 2)
                {
                    FirstReceived.Set();
                    Thread.Sleep(800);
                }
                else
                {
                    ProcessingDelay = now - observed;
                    Merged = decision.ShouldMerge;
                    MergedUsingProcessingClock = oldDecision.ShouldMerge;
                    Complete = true;
                }
            }

            public void Dispose() { DestroyHandle(); FirstReceived.Dispose(); }
        }

        private static void WebsiteTitleDiagnosticsStayBounded()
        {
            var type = typeof(ClipStore).Assembly.GetType("Clipman.WebsiteTitleDiagnostics");
            Assert(type != null, "Routine website failures have no bounded in-memory diagnostics.");
            var diagnostics = Activator.CreateInstance(type, true);
            for (var index = 0; index < 1000; index++)
                type.GetMethod("RecordFailure").Invoke(diagnostics, new object[] { "The website returned HTTP 403. https://private.example/token" });
            var summary = (string)type.GetMethod("Summary").Invoke(diagnostics, null);
            Assert(summary.Contains("1000") && summary.Contains("HTTP 403"), "Website failure counts or reason were lost.");
            Assert(summary.Length < 256 && !summary.Contains("private.example") && !summary.Contains("token"), "Website diagnostics retained private URL details or grew without bounds.");
        }

        private static void ClearHistorySurvivesStaleDevice()
        {
            WithCustomDataFolder((settings, folder) =>
            {
                var path = Path.Combine(folder, "clipman-history.clipdb");
                var password = StartupUnlockFixture.Password;
                var now = TimeUtil.NowUnixMs();
                var removedEarlier = new DeletedClipEntry { Id = "previously-deleted", DeletedUnixMs = now };
                var stale = new ClipDatabase
                {
                    Entries = Enumerable.Range(0, 2736).Select(i => new ClipEntry
                    {
                        Id = "clip-" + i,
                        Text = "Fixture " + i,
                        CreatedUnixMs = now - 1000,
                        LastUsedUnixMs = now - 1000,
                        Pinned = i == 0,
                        Name = i == 1 ? "Named fixture" : string.Empty
                    }).ToList(),
                    DeletedEntries = new List<DeletedClipEntry> { removedEarlier }
                };
                ClipDatabaseFile.SaveAtomic(path, stale, password);
                var backup = Path.Combine(folder, "clipman-history.before-clear-history-fixture.clipdb");
                File.Copy(path, backup);
                using (var store = new ClipStore(path, password, "Desktop fixture"))
                {
                    Assert(store.ClearHistory(), "Clear could not save the encrypted fixture.");
                    Assert(store.ClearHistory(), "Clearing an already empty history failed.");
                }

                var cleared = ClipDatabaseFile.Load(path, password);
                Assert(cleared.Entries.Count == 0, "Clear did not remove all entries, including pinned and named clips.");
                Assert(cleared.DeletedEntries.Count == 2737 && cleared.DeletedEntries.Any(d => d.Id == removedEarlier.Id),
                    "Clear did not persist deletion records for the old clips and retain earlier deletions.");
                SyncConflictResolver.MergeInto(stale, cleared);
                Assert(stale.Entries.Count == 0, "A stale peer retained entries after merging the clear.");
                var offlineSnapshot = ClipDatabaseFile.Load(backup, password);
                var newCopy = new ClipEntry { Id = "new-copy", Text = "Fixture 0", CreatedUnixMs = TimeUtil.NowUnixMs() + 1000 };
                offlineSnapshot.Entries.Add(newCopy);
                SyncConflictResolver.MergeInto(cleared, offlineSnapshot);
                Assert(cleared.Entries.Count == 1 && cleared.Entries[0].Id == newCopy.Id,
                    "The stale snapshot restored cleared entries or the clear blocked a genuinely new copy.");

                var conflict = Path.Combine(folder, "clipman-history (Phone conflicted copy).clipdb");
                File.Copy(backup, conflict);
                using (var reopened = new ClipStore(path, password, "Desktop fixture"))
                    Assert(reopened.GetEntries().Count == 0, "A stale provider conflict file restored cleared entries.");
                Assert(!File.Exists(conflict) && File.Exists(backup), "Conflict recovery did not preserve the separate backup.");
            });
        }

        private static void ServerCacheStartupRequestsPassword()
        {
            using (var fixture = new StartupUnlockFixture())
            {
                fixture.Encrypt(fixture.CachePath);
                fixture.Resolve(message => { fixture.Prompts++; return StartupUnlockFixture.Password; });
                Assert(fixture.Prompts == 1, "Encrypted server cache did not request its password.");
                Assert(fixture.SessionPassword == StartupUnlockFixture.Password, "Server cache remained locked.");
                Assert(!fixture.Settings.RememberDatabasePassword && string.IsNullOrEmpty(fixture.Settings.ProtectedDatabasePassword),
                    "Session-only unlock unexpectedly saved the password.");
                Assert(fixture.Settings.DatabaseEncryptionEnabled, "Encrypted cache was treated as unencrypted.");
                using (var store = new ClipStore(fixture.CachePath, fixture.SessionPassword, "fixture"))
                    Assert(store.GetEntries().Single().Text == "retained fixture", "Cache contents changed during unlock.");
            }
        }

        private static void StartupUnlockPreservesRememberChoice()
        {
            foreach (var saved in new[] { "", "invalid-protected-password", DatabasePasswordProtector.Protect(StartupUnlockFixture.Password) })
            using (var fixture = new StartupUnlockFixture())
            {
                fixture.Encrypt(fixture.CachePath);
                fixture.Settings.RememberDatabasePassword = true;
                fixture.Settings.DatabaseEncryptionEnabled = true;
                fixture.Settings.ProtectedDatabasePassword = saved;
                fixture.Store.Save(fixture.Settings);
                fixture.Resolve(message => { fixture.Prompts++; return StartupUnlockFixture.Password; });
                Assert(fixture.Settings.RememberDatabasePassword, "Startup cleared the remembered-password preference.");
                Assert(fixture.Store.DatabasePassword(fixture.Settings) == StartupUnlockFixture.Password, "Remembered password did not round trip.");
                Assert(fixture.Prompts == (saved == "" || saved == "invalid-protected-password" ? 1 : 0), "Unexpected password prompt count.");
                var reloaded = fixture.Store.Load();
                Assert(reloaded.RememberDatabasePassword && fixture.Store.DatabasePassword(reloaded) == StartupUnlockFixture.Password,
                    "Remembered password was not retained after reloading settings.");
            }
            using (var fixture = new StartupUnlockFixture())
            {
                fixture.Encrypt(fixture.CachePath);
                fixture.SessionPassword = StartupUnlockFixture.Password;
                fixture.Resolve(message => { throw new InvalidOperationException("Existing session password should not prompt."); });
                Assert(!fixture.Settings.RememberDatabasePassword, "Existing session password changed the remember choice.");
            }
        }

        private static void StartupUnlockCancellationPreservesData()
        {
            using (var fixture = new StartupUnlockFixture())
            {
                fixture.Encrypt(fixture.CachePath);
                fixture.Settings.RememberDatabasePassword = true;
                fixture.Settings.DatabaseEncryptionEnabled = true;
                fixture.Settings.ProtectedDatabasePassword = "invalid-protected-password";
                fixture.Store.Save(fixture.Settings);
                var settingsBefore = File.ReadAllBytes(fixture.Store.SettingsPath);
                var cacheBefore = File.ReadAllBytes(fixture.CachePath);
                Expect<OperationCanceledException>(() => fixture.Resolve(message => null));
                Assert(settingsBefore.SequenceEqual(File.ReadAllBytes(fixture.Store.SettingsPath)), "Cancellation rewrote settings.");
                Assert(cacheBefore.SequenceEqual(File.ReadAllBytes(fixture.CachePath)), "Cancellation rewrote encrypted history.");
                Assert(fixture.Settings.RememberDatabasePassword && fixture.Settings.ProtectedDatabasePassword == "invalid-protected-password",
                    "Cancellation changed password preferences in memory.");
            }
        }

        private static void StartupUnlockRetriesIncorrectPassword()
        {
            using (var fixture = new StartupUnlockFixture())
            {
                fixture.Encrypt(fixture.CachePath);
                fixture.Settings.RememberDatabasePassword = true;
                fixture.Settings.DatabaseEncryptionEnabled = true;
                fixture.Store.Save(fixture.Settings);
                var before = File.ReadAllBytes(fixture.Store.SettingsPath);
                var cacheBefore = File.ReadAllBytes(fixture.CachePath);
                fixture.Resolve(message =>
                {
                    Assert(before.SequenceEqual(File.ReadAllBytes(fixture.Store.SettingsPath)), "Invalid password was saved before validation.");
                    using (var dialog = new PasswordPromptForm("History password", message))
                    {
                        var label = dialog.Controls.OfType<Label>().Single();
                        var size = TextRenderer.MeasureText(message, label.Font, new Size(label.Width, int.MaxValue), TextFormatFlags.WordBreak);
                        Assert(size.Height <= label.Height, "Unlock prompt message is clipped.");
                        Assert(dialog.AcceptButton != null && dialog.CancelButton != null, "Unlock prompt lost Enter/Escape actions.");
                    }
                    return ++fixture.Prompts == 1 ? "wrong fixture password" : StartupUnlockFixture.Password;
                });
                Assert(fixture.Prompts == 2, "Incorrect password was not retried.");
                Assert(fixture.Store.DatabasePassword(fixture.Settings) == StartupUnlockFixture.Password, "Wrong password was remembered.");
                Assert(cacheBefore.SequenceEqual(File.ReadAllBytes(fixture.CachePath)), "Unlock modified the encrypted cache.");
            }
        }

        private static void StartupUnlockCoversSeedAndAuxiliaryHistory()
        {
            foreach (var location in new[] { "seed", "files", "secrets" })
            using (var fixture = new StartupUnlockFixture())
            {
                var path = location == "seed" ? fixture.Settings.DatabasePath
                    : location == "files" ? fixture.Store.DefaultFileHistoryDatabasePath() : fixture.Store.DefaultSecretsDatabasePath();
                fixture.Encrypt(path);
                fixture.Resolve(message => { fixture.Prompts++; return StartupUnlockFixture.Password; });
                Assert(fixture.Prompts == 1 && fixture.SessionPassword == StartupUnlockFixture.Password,
                    "Encrypted " + location + " history did not request an unlock password.");
                Assert(ClipDatabaseFile.IsEncryptedFile(path), "Startup removed encryption from " + location + " history.");
            }
        }

        private static void StartupUnlockIgnoresUnusedSeed()
        {
            using (var fixture = new StartupUnlockFixture())
            {
                fixture.Encrypt(fixture.Settings.DatabasePath);
                ClipDatabaseFile.SaveAtomic(fixture.CachePath, new ClipDatabase());
                fixture.Resolve(message => { throw new InvalidOperationException("An unused encrypted seed must not lock a plaintext active cache."); });
                Assert(string.IsNullOrEmpty(fixture.SessionPassword), "Unused seed changed the active cache password.");
            }
        }

        private static void QuotedDataPathSurvivesRestart()
        {
            WithCustomDataFolder((store, folder) =>
            {
                var parser = typeof(PreferencesForm).GetMethod("DatabasePathFromFolderOrFile", BindingFlags.NonPublic | BindingFlags.Static);
                Func<string, string> parse = value => (string)parser.Invoke(null, new object[] { value });
                var database = Path.Combine(folder, "clipman-history.clipdb");
                Assert(parse(" \"" + folder + "\\\" ") == database, "Quoted folder with a trailing separator did not resolve.");
                var explicitFile = Path.Combine(folder, "named history.clipdb");
                Assert(parse("\"" + explicitFile + "\"") == explicitFile, "Quoted explicit file did not resolve.");
                var driveRoot = Path.GetPathRoot(folder);
                Assert(parse("\"" + driveRoot + "\"") == Path.Combine(driveRoot, "clipman-history.clipdb"), "Quoted drive root became drive-relative.");
                Assert(parse("\"" + folder) == string.Empty, "An unmatched quote was accepted as a path.");
                var settings = new AppSettings
                {
                    DatabasePath = parse("\"" + folder + "\""),
                    UseDefaultDatabasePath = false,
                    RememberDatabasePassword = true,
                    ProtectedDatabasePassword = DatabasePasswordProtector.Protect(StartupUnlockFixture.Password)
                };
                store.Save(settings);
                var restart = new SettingsStore(store.AppDirectory);
                var loaded = restart.Load();
                Assert(loaded.DatabasePath == database && restart.SettingsDirectory == folder, "Restart lost the selected folder.");
                Assert(loaded.RememberDatabasePassword && restart.DatabasePassword(loaded) == StartupUnlockFixture.Password,
                    "Restart lost the protected password.");
            });
        }

        private static void CustomFolderIsNotPortableDefault()
        {
            WithCustomDataFolder((store, folder) =>
            {
                var database = Path.Combine(folder, "clipman-history.clipdb");
                store.Save(new AppSettings { DatabasePath = database, UseDefaultDatabasePath = false });
                Assert(!store.IsCurrentDefaultDatabasePath(database), "Startup recovery would mark the selected custom folder as portable.");
                Assert(store.IsCurrentDefaultDatabasePath(Path.Combine(store.AppSettingsDirectory, "clipman-history.clipdb")),
                    "Startup recovery did not recognize the actual portable default.");
            });
        }

        private static void MissingCustomSettingsDoNotResetPreferences()
        {
            WithCustomDataFolder((store, folder) =>
            {
                var database = Path.Combine(folder, "clipman-history.clipdb");
                ClipDatabaseFile.SaveAtomic(database, new ClipDatabase(), StartupUnlockFixture.Password);
                store.Save(new AppSettings
                {
                    DatabasePath = database,
                    UseDefaultDatabasePath = false,
                    RememberDatabasePassword = true,
                    ProtectedDatabasePassword = DatabasePasswordProtector.Protect(StartupUnlockFixture.Password)
                });
                var settingsPath = store.SettingsPath;
                var pointerPath = Path.Combine(store.AppSettingsDirectory, "settings-location.json");
                var pointerBefore = File.ReadAllBytes(pointerPath);
                var historyBefore = File.ReadAllBytes(database);
                var hidden = settingsPath + ".unavailable";
                File.Move(settingsPath, hidden);
                var blocked = false;
                try { new SettingsStore(store.AppDirectory).Load(); }
                catch (IOException) { blocked = true; }
                Assert(blocked && !File.Exists(settingsPath), "Startup recreated the unavailable machine settings as defaults.");
                Assert(pointerBefore.SequenceEqual(File.ReadAllBytes(pointerPath)), "Startup changed the remembered folder.");
                Assert(historyBefore.SequenceEqual(File.ReadAllBytes(database)), "Startup changed encrypted history.");
                File.WriteAllText(settingsPath, "null");
                blocked = false;
                try { new SettingsStore(store.AppDirectory).Load(); }
                catch (IOException) { blocked = true; }
                Assert(blocked && File.ReadAllText(settingsPath) == "null", "Startup overwrote an incomplete settings file.");
                File.Delete(settingsPath);
                File.Move(hidden, settingsPath);
                var restart = new SettingsStore(store.AppDirectory);
                var loaded = restart.Load();
                Assert(loaded.RememberDatabasePassword && restart.DatabasePassword(loaded) == StartupUnlockFixture.Password,
                    "Restoring the settings file did not restore the protected password.");
            });
        }

        private static void WithCustomDataFolder(Action<SettingsStore, string> action)
        {
            var root = Path.Combine(Path.GetTempPath(), "ClipmanCustomSettings-" + Guid.NewGuid().ToString("N"));
            var folder = Path.Combine(root, "Shared data", "Settings");
            Directory.CreateDirectory(folder);
            try { action(new SettingsStore(Path.Combine(root, "Portable")), folder); }
            finally { Directory.Delete(root, true); }
        }

        private sealed class StartupUnlockFixture : IDisposable
        {
            internal const string Password = "fixture history password";
            private readonly string root;
            private readonly ClipmanApplicationContext context;
            private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
            internal readonly SettingsStore Store;
            internal readonly AppSettings Settings;
            internal readonly string CachePath;
            internal int Prompts;

            internal StartupUnlockFixture()
            {
                root = Path.Combine(Path.GetTempPath(), "ClipmanStartupUnlock-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(root);
                Store = new SettingsStore(root);
                Settings = new AppSettings { StorageMode = "Server", DatabasePath = Store.DefaultDatabasePath(), UseDefaultDatabasePath = true };
                Store.Save(Settings);
                CachePath = Path.Combine(root, "cache.clipdb");
                // Bypass application startup: never register real hotkeys or touch the real cache.
                context = (ClipmanApplicationContext)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(ClipmanApplicationContext));
                typeof(ClipmanApplicationContext).GetField("settingsStore", PrivateInstance).SetValue(context, Store);
                typeof(ClipmanApplicationContext).GetField("settings", PrivateInstance).SetValue(context, Settings);
                SessionPassword = "";
            }

            internal string SessionPassword
            {
                get { return (string)typeof(ClipmanApplicationContext).GetField("databasePassword", PrivateInstance).GetValue(context); }
                set { typeof(ClipmanApplicationContext).GetField("databasePassword", PrivateInstance).SetValue(context, value); }
            }

            internal void Encrypt(string path)
            {
                var database = new ClipDatabase();
                database.Entries.Add(new ClipEntry { Text = "retained fixture" });
                ClipDatabaseFile.SaveAtomic(path, database, Password);
            }

            internal void Resolve(Func<string, string> prompt)
            {
                try
                {
                    typeof(ClipmanApplicationContext).GetMethod("ResolveDatabasePassword", PrivateInstance, null,
                        new[] { typeof(string), typeof(Func<string, string>) }, null).Invoke(context, new object[] { CachePath, prompt });
                }
                catch (TargetInvocationException ex) { throw ex.InnerException; }
            }

            public void Dispose() { Directory.Delete(root, true); }
        }

        private static void PlainF1IsNeverCaptured()
        {
            var method = typeof(PreferencesForm).GetMethod("HotkeyBoxKeyDown", BindingFlags.NonPublic | BindingFlags.Static);
            using (var field = new TextBox { Text = "Control+Alt+H" })
            {
                var key = new KeyEventArgs(Keys.F1);
                method.Invoke(null, new object[] { field, key });
                Assert(!key.Handled && !key.SuppressKeyPress && field.Text == "Control+Alt+H",
                    "Plain F1 must pass to help, not beep or replace a shortcut.");
                using (var entry = new EntryPropertiesForm(new ClipEntry { Text = "test" }, false, "", QuickPasteModes.CopyOnly, false))
                using (var secret = new SecretEditorForm(new SecretEntry(), true))
                {
                    foreach (var editor in new Form[] { entry, secret })
                    {
                        var handlerName = editor is EntryPropertiesForm ? "QuickCopyHotkeyBoxKeyDown" : "HotkeyBoxKeyDown";
                        var handler = editor.GetType().GetMethod(handlerName, BindingFlags.NonPublic | BindingFlags.Instance);
                        key = new KeyEventArgs(Keys.F1);
                        handler.Invoke(editor, new object[] { field, key });
                        Assert(!key.Handled && !key.SuppressKeyPress && field.Text == "Control+Alt+H",
                            "Plain F1 must not replace an entry or secret shortcut.");
                    }
                }
            }
        }

        private static void RegisteredShortcutsRecordIntoFocusedEditor()
        {
            using (var form = new Form())
            using (var otherForm = new Form())
            {
                var editor = new HotkeyCaptureBox();
                var text = new TextBox { Text = "ordinary text" };
                form.Controls.Add(editor);
                form.Controls.Add(text);
                var shortcut = new IntPtr(((int)Keys.Oem5 << 16) | (int)(NativeMethods.Modifiers.Control | NativeMethods.Modifiers.Alt));
                Assert(HotkeyCaptureBox.TryCapture(editor, form, shortcut), "A registered shortcut must be consumed in the editor.");
                Assert(editor.Text == "Ctrl+Alt+\\", "The recorder must retain the actual virtual key and modifiers.");
                var windowsShortcut = new IntPtr(((int)Keys.H << 16) | (int)(NativeMethods.Modifiers.Windows | NativeMethods.Modifiers.Alt));
                Assert(HotkeyCaptureBox.TryCapture(editor, form, windowsShortcut) && editor.Text == "Alt+Win+H",
                    "Capture must use the modifier bits carried by the hotkey message.");
                Assert(!HotkeyCaptureBox.TryCapture(text, form, shortcut) && text.Text == "ordinary text",
                    "An ordinary focused field must leave the global action available.");
                Assert(!HotkeyCaptureBox.TryCapture(editor, otherForm, shortcut) && editor.Text == "Alt+Win+H",
                    "A shortcut editor in a background form must leave the global action available.");
            }
        }

        private static void ImageViewerFilesPreserveHistory()
        {
            var directory = NewRegressionDirectory();
            try
            {
                var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
                var payload = new RichTextPayload { HtmlFragment = RichImageData.BuildHtml(png, "image/png", "camera.png", ""), PreferredFormat = "Html" };
                var entry = new ClipEntry { Text = "original image label", RichText = payload, CreatedUnixMs = 1700000000000L, SourceMachine = "Test device" };
                var path = RichImageData.CreateViewerFile(entry, directory);
                Assert(File.ReadAllBytes(path).SequenceEqual(png), "Opening an image re-encoded its bytes.");
                Assert(File.GetLastWriteTimeUtc(path) == TimeUtil.FromUnixMs(entry.CreatedUnixMs).ToUniversalTime(), "Opening an image changed its captured date.");
                Assert(entry.Text == "original image label" && ReferenceEquals(entry.RichText, payload), "Opening changed the saved entry.");
                Assert(RichImageData.CreateViewerFile(new ClipEntry { Text = "not an image" }, directory) == null, "Non-image content became a viewer file.");
                Assert(RichImageData.SourceImageFileName("Firefox", "image/png") == "Clipboard image - Firefox.png", "Image names lost their capture source.");
                Assert(RichImageData.SourceImageFileName("../Bad:App\u202e", "image/jpeg") == "Clipboard image - ..BadApp.jpg", "Image source names were not sanitized.");
                Assert(RichImageData.SourceImageFileName("", "image/png") == "Clipboard image.png", "Unknown sources should retain the generic name.");
            }
            finally { Directory.Delete(directory, true); }
        }

        private static void ContextHelpPreservesExplanations()
        {
            using (var form = new Form())
            using (var field = new TextBox { AccessibleName = "History password", AccessibleDescription = "Unlock the encrypted history.", Text = "private-password", UseSystemPasswordChar = true })
            {
                form.Controls.Add(field);
                ContextHelp.Prepare(form, true);
                Assert(field.AccessibleDescription == string.Empty, "Preferences hints should not repeat automatically.");
                Assert(ContextHelp.Description(field) == "Unlock the encrypted history.", "F1 must retain the existing explanation.");
                ContextHelp.SetDescription(field, "Updated unlock help.");
                Assert(field.AccessibleDescription == string.Empty && ContextHelp.Description(field) == "Updated unlock help.",
                    "Dynamic help must update without returning to automatic speech.");
                Assert(!ContextHelp.Description(field).Contains(field.Text), "Help must never read a private field value.");
                using (var dialog = new ContextHelpDialog(ContextHelp.ControlName(field), ContextHelp.Description(field)))
                {
                    var viewer = dialog.Controls.OfType<TextBox>().Single();
                    Assert(viewer.ReadOnly && viewer.Multiline && !viewer.AcceptsTab, "Help must be selectable and allow Tab to leave.");
                    Assert(dialog.CancelButton != null, "Escape must close help.");
                }
            }
        }

        private static void PreferencesHaveContextHelp()
        {
            var forms = new Form[] {
                new PreferencesForm(new AppSettings(), _ => System.Threading.Tasks.Task.FromResult(false), _ => {}, () => false),
                new EntryPropertiesForm(new ClipEntry { Text = "test" }, false, "", QuickPasteModes.CopyOnly, false),
                new EntryPropertiesForm(new ClipEntry { Text = "test" }, false, "", QuickPasteModes.CopyOnly, false, true),
                new SecretEditorForm(new SecretEntry(), true),
                new SecretsForm(null, () => {}, _ => {}),
                new GroupPromptForm("", new[] { "Test" }),
                new RunningProcessPickerForm(),
                new PasswordPromptForm("Unlock", "Enter the history password."),
                new TextViewerForm("test"),
                new SyncChannelEditorForm(null, new List<string>(), new List<string>(), new SyncRulesDocument(), -1),
                new SyncDeviceSubscriptionForm("Test device", new List<SyncChannel>(), new List<string>()),
                (Form)Activator.CreateInstance(typeof(ExportPasswordForm), BindingFlags.NonPublic | BindingFlags.Instance, null, new object[] { false, new Func<string, bool>(_ => false) }, null)
            };
            try
            {
                var missing = new List<string>();
                Action<Control> inspect = null;
                inspect = parent =>
                {
                    foreach (Control control in parent.Controls)
                    {
                        if (control is TextBoxBase || control is NumericUpDown || control is ComboBox || control is ButtonBase || control is ListBox || control is TabControl)
                        {
                            Assert(string.IsNullOrEmpty(control.AccessibleDescription),
                                "Explanations belong in F1, not automatic speech: " + ContextHelp.ControlName(control));
                            var help = ContextHelp.Description(control);
                            if (help.StartsWith("Enter or review") || help.StartsWith("Type a number") || help.StartsWith("Choose an option") || help.StartsWith("Space changes") || help.StartsWith("Activate this command") || help.StartsWith("Navigate items"))
                                missing.Add(ContextHelp.ControlName(control));
                        }
                        inspect(control);
                    }
                };
                foreach (var form in forms) inspect(form);
                Assert(missing.Count == 0, "Missing help: " + string.Join("; ", missing.Distinct().ToArray()));
            }
            finally { foreach (var form in forms) form.Dispose(); }
        }

        private static void QuickClipRestoresOneExistingDraft()
        {
            var directory = Path.Combine(Path.GetTempPath(), "ClipmanWindowsRegression-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                using (var store = new ClipStore(Path.Combine(directory, "history.clipdb")))
                using (var history = CreateTestHistoryForm(store, () => new List<ClipboardEventSummary>()))
                using (var timer = new System.Windows.Forms.Timer { Interval = 50 })
                using (var loop = new ApplicationContext())
                {
                    var phase = 0;
                    var retained = false;
                    var toggled = false;
                    EntryPropertiesForm original = null;
                    Exception failure = null;
                    var ticks = 0;
                    var toggle = typeof(HistoryForm).GetMethod("ToggleQuickClip", BindingFlags.Instance | BindingFlags.NonPublic,
                        null, new[] { typeof(bool) }, null);
                    timer.Tick += (sender, args) =>
                    {
                        try
                        {
                            Assert(++ticks < 40, "Quick Clip draft test timed out.");
                            if (phase == 0)
                            {
                                original = Application.OpenForms.OfType<EntryPropertiesForm>().SingleOrDefault();
                                if (original == null) return;
                                original.Controls.OfType<TextBox>().Single(control => control.Multiline).Text = "Keep this unfinished draft";
                                toggle.Invoke(history, new object[] { true });
                                Assert(!history.Visible, "Quick Clip did not hide its history owner.");
                                phase = 1;
                                return;
                            }
                            Assert(!original.IsDisposed, "Hiding Quick Clip disposed its unfinished draft after the message loop resumed.");
                            if (phase == 1)
                            {
                                Assert(!history.Visible && !original.Visible, "Hiding Quick Clip revealed History after the message loop resumed.");
                                toggle.Invoke(history, new object[] { false });
                                toggled = history.Visible && original.Visible;
                                history.HideWithQuickClip();
                                phase = 2;
                                return;
                            }
                            if (phase == 2)
                            {
                                history.Show();
                                history.ShowQuickClip();
                                phase = 3;
                                return;
                            }
                            Assert(Application.OpenForms.OfType<EntryPropertiesForm>().Count() == 1,
                                "Repeated Quick Clip opened another editor instead of restoring the draft.");
                            retained = original.Visible && original.Controls.OfType<TextBox>().Single(control => control.Multiline).Text == "Keep this unfinished draft";
                        }
                        catch (Exception ex) { failure = ex; }
                        timer.Stop();
                        foreach (var editor in Application.OpenForms.OfType<EntryPropertiesForm>().ToArray())
                        {
                            editor.DialogResult = DialogResult.Cancel;
                            editor.Close();
                        }
                        loop.ExitThread();
                    };
                    history.Show();
                    history.BeginInvoke(new Action(history.ShowQuickClip));
                    timer.Start();
                    Application.Run(loop);
                    if (failure != null) throw failure;
                    Assert(retained, "Restoring Quick Clip lost or left the original draft hidden.");
                    Assert(toggled, "The Quick Clip hotkey must hide and restore the same draft.");
                    Assert(store.GetEntries().Count == 0, "Cancelling the restored draft unexpectedly saved it.");
                }
            }
            finally { Directory.Delete(directory, true); }
        }

        private static void QuickClipSavesAndCancelsDraft()
        {
            var directory = Path.Combine(Path.GetTempPath(), "ClipmanWindowsRegression-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                using (var store = new ClipStore(Path.Combine(directory, "history.clipdb")))
                using (var history = CreateTestHistoryForm(store, () => new List<ClipboardEventSummary>()))
                {
                    history.Show();
                    var completed = 0;
                    history.ShowQuickClip(() => completed++);
                    var cancelled = Application.OpenForms.OfType<EntryPropertiesForm>().Single();
                    cancelled.Controls.OfType<TextBox>().Single(control => control.Multiline).Text = "Discard this draft";
                    cancelled.CancelButton.PerformClick();
                    Assert(cancelled.IsDisposed && completed == 1, "Cancel did not end the draft exactly once.");
                    Assert(store.GetEntries().Count == 0, "Cancel saved the unfinished draft.");
                    history.ShowQuickClip(() => completed++);
                    var saved = Application.OpenForms.OfType<EntryPropertiesForm>().Single();
                    saved.Controls.OfType<TextBox>().Single(control => control.Multiline).Text = "Save this draft";
                    saved.AcceptButton.PerformClick();
                    Assert(WaitUntil(() => { Application.DoEvents(); return saved.IsDisposed && completed == 2; }, 5000),
                        "The background save did not end the draft exactly once.");
                    Assert(store.GetEntries().Single().Text == "Save this draft", "Save did not persist exactly the submitted draft.");
                    Assert(!history.RestoreQuickClip(), "A completed draft remained available for restoration.");
                }
            }
            finally { Directory.Delete(directory, true); }
        }

        private static void UrlOnlyClipboardItemsAreImportedAsLinks()
        {
            const string url = "https://example.com/article?from=browser";
            var data = new DataObject();
            data.SetData("UniformResourceLocatorW", false,
                new MemoryStream(Encoding.Unicode.GetBytes(url + "\0")));
            Assert(!data.GetDataPresent(DataFormats.UnicodeText, false),
                "A URL-only clipboard item should not masquerade as Unicode text.");
            Assert(ClipboardUrlData.TryRead(data) == url,
                "The URL-only clipboard representation should produce its web address.");
            var snapshot = ClipmanApplicationContext.SnapshotClipboardData(data);
            Assert(snapshot != null && (string)snapshot.GetData(DataFormats.UnicodeText, false) == url,
                "Quick Paste must be able to restore a URL-only clipboard item.");

            var legacy = new DataObject();
            legacy.SetData("UniformResourceLocator", false,
                new MemoryStream(Encoding.ASCII.GetBytes(url + "\0")));
            Assert(ClipboardUrlData.TryRead(legacy) == url,
                "Legacy URL-only clipboard items should also be readable.");

            var file = new DataObject();
            file.SetData("UniformResourceLocatorW", false,
                new MemoryStream(Encoding.Unicode.GetBytes("file:///C:/private.txt\0")));
            Assert(ClipboardUrlData.TryRead(file) == null,
                "Local file URLs must not bypass file-history handling.");
        }

        private static void DatabaseContainerCapsAreAligned()
        {
            Assert(ServerStorageClient.MaximumServerTransferBytes == 272L * 1024L * 1024L,
                "The client server-transfer cap should be exactly 272 MiB.");
            Assert(ClipDatabaseFile.MaximumLocalDatabaseFileBytes == ServerStorageClient.MaximumServerTransferBytes,
                "Local and server-transfer container compatibility should remain aligned.");
            Assert(ClipDatabaseFile.MaximumLocalDatabaseFileBytes > ClipDatabaseFile.MaximumDecompressedDatabaseBytes,
                "The local container limit must allow bounded encryption and compression overhead.");
            ClipDatabaseFile.ValidateLocalDatabaseFileLength(ServerStorageClient.MaximumServerTransferBytes);
            ServerStorageClient.ValidateServerTransferLength(ServerStorageClient.MaximumServerTransferBytes);
            Expect<InvalidDataException>(() => ClipDatabaseFile.ValidateLocalDatabaseFileLength(ClipDatabaseFile.MaximumLocalDatabaseFileBytes + 1));
            Expect<InvalidDataException>(() => ServerStorageClient.ValidateServerTransferLength(ServerStorageClient.MaximumServerTransferBytes + 1));
        }

        private static void BoundedExactReadsHandlePartialStreams()
        {
            var expected = Enumerable.Range(0, 41).Select(value => (byte)value).ToArray();
            using (var stream = new PartialReadStream(expected, 3))
            {
                var actual = ClipDatabaseFile.ReadExact(stream, expected.Length);
                Assert(expected.SequenceEqual(actual), "ReadExact did not preserve data returned in partial reads.");
            }
            using (var stream = new PartialReadStream(new byte[] { 1, 2, 3 }, 1))
            {
                Expect<EndOfStreamException>(() => ClipDatabaseFile.ReadExact(stream, 4));
            }
            Expect<ArgumentOutOfRangeException>(() => ClipDatabaseFile.ReadExact(new MemoryStream(), -1));
        }

        private static void EncryptedDatabaseRoundTrip()
        {
            var directory = Path.Combine(Path.GetTempPath(), "ClipmanWindowsRegression-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var path = Path.Combine(directory, "history.clipdb");
                var database = new ClipDatabase();
                database.Entries.Add(new ClipEntry { Text = "Encrypted round trip", Name = "Test entry" });
                ClipDatabaseFile.SaveAtomic(path, database, "correct horse battery staple");
                var restored = ClipDatabaseFile.Load(path, "correct horse battery staple");
                Assert(restored.Entries.Count == 1 && restored.Entries[0].Text == "Encrypted round trip",
                    "The encrypted database did not round trip through the bounded reader.");
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void UrlLengthIsBounded()
        {
            const string prefix = "https://example.com/";
            var maximum = prefix + new string('a', LinkPresentation.MaximumUrlCharacters - prefix.Length);
            var overlong = maximum + "a";
            Uri uri;
            Assert(maximum.Length == 8192 && LinkPresentation.TryGetUri(maximum, out uri), "An URL at the documented boundary should remain valid.");
            Assert(!LinkPresentation.TryGetUri(overlong, out uri), "An overlong URL reached URI presentation parsing.");

            var parsedOverlong = new Uri(overlong, UriKind.Absolute);
            string reason;
            Assert(!LinkTitleFetcher.CanOffer(parsedOverlong, out reason), "An overlong URL was offered for website-title retrieval.");
            Assert(reason.IndexOf("8192", StringComparison.Ordinal) >= 0, "The overlong URL rejection was not useful to the user.");
            Assert(LinkPresentation.Destination(parsedOverlong).Length == 0, "An overlong URL reached destination unescaping.");
            Assert(LinkPresentation.OfflineLabel(parsedOverlong).Length == 0, "An overlong URL reached offline-label parsing.");
        }

        private static void OpenLinkAcceptsOnlyStandaloneWebLinks()
        {
            Uri uri;
            Assert(LinkPresentation.TryGetWebUri(new ClipEntry { Text = "https://example.com/article" }, out uri),
                "A standalone HTTPS entry should be openable.");
            Assert(LinkPresentation.TryGetWebUri(new ClipEntry { Text = "https://example.com/article  link" }, out uri),
                "A standalone URL with a screen-reader role suffix should be openable.");
            Assert(!LinkPresentation.TryGetWebUri(new ClipEntry { Text = "Read https://example.com/article" }, out uri),
                "Ordinary prose containing an URL must not be opened as a link.");
            Assert(!LinkPresentation.TryGetWebUri(new ClipEntry { Text = "clipman://example.com/setup" }, out uri),
                "Clipman configuration links must not be opened by the browser shortcut.");
        }

        private static void EntryPreviewHandlesSelectionShortcuts()
        {
            const string first = "https://example.com/a(b)";
            const string second = "http://example.org/q?part=2";
            const string post = "Read (" + first + ").\r\nThen " + second + " or clipman://example.net.";
            var start = post.IndexOf(first, StringComparison.Ordinal);
            var secondStart = post.IndexOf(second, StringComparison.Ordinal);
            Assert(LinkPresentation.WebUriAtSelection(post, start + first.Length, 0).AbsoluteUri == first,
                "F4 included wrapping prose punctuation or lost a URL parenthesis.");
            Assert(LinkPresentation.WebUriAtSelection(post, secondStart + 2, 5).AbsoluteUri == second,
                "Selecting part of a link did not resolve its full URL.");
            Assert(LinkPresentation.WebUriAtSelection(post, 0, post.Length) == null &&
                   LinkPresentation.WebUriAtSelection(post, 0, 4) == null &&
                   LinkPresentation.WebUriAtSelection(post, post.IndexOf("clipman:", StringComparison.Ordinal), 0) == null,
                "F4 accepted an ambiguous selection, ordinary text, or a private configuration link.");

            string copied = null;
            Uri opened = null;
            var details = new[] { new KeyValuePair<string, string>("Name", "Private post name"),
                new KeyValuePair<string, string>("Device", "Private device name") };
            using (var form = new TextViewerForm("Entry preview", post + "\r\n" + first, "Clipboard entry text", "", false, details, null,
                selection => { copied = selection; return true; }, uri => opened = uri))
            {
                form.ShowInTaskbar = false;
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(-32000, -32000);
                Exception failure = null;
                form.Shown += (sender, args) => form.BeginInvoke(new Action(() =>
                {
                    try
                    {
                            var field = form.Controls.OfType<TableLayoutPanel>().Single().Controls.OfType<TextBoxBase>().Single();
                            Assert(field.Focused, "F4 did not focus the preview text.");
                            var processKey = typeof(TextViewerForm).GetMethod("ProcessCmdKey", BindingFlags.Instance | BindingFlags.NonPublic);
                            Func<Keys, bool> press = keys => (bool)processKey.Invoke(form, new object[] { new Message(), keys });
                            PressPreviewKey(field, Keys.Enter);
                            Assert(copied == null && form.Visible, "An empty Enter selection copied something or dismissed F4.");
                            field.Select(0, 4);
                            PressPreviewKey(field, Keys.Enter);
                            Assert(copied == "Read" && form.Visible, "Enter did not copy just the selection and keep F4 open.");
                            field.Select(secondStart + 2, 0);
                            Assert(press(Keys.Alt | Keys.Enter) && opened != null && opened.AbsoluteUri == second && form.Visible,
                                "Alt+Enter did not open the link at the cursor and keep F4 open.");
                            var lists = form.Controls.OfType<TableLayoutPanel>().Single().Controls.OfType<ListView>().ToArray();
                            var links = lists.Single(list => list.AccessibleName == "Links");
                            Assert(links.AccessibilityObject.Name == "Links" && links.View == View.Details && links.Items.Count == 2 &&
                                   links.Items[0].Text == first && links.Items[1].Text == second,
                                "The Links list did not expose unique web addresses in reading order.");
                            PressPreviewKey(field, Keys.Tab);
                            Assert(links.Focused && links.SelectedIndices[0] == 0, "Tab did not reach the Links list with the first link selected.");
                            PressPreviewKey(links, Keys.Down);
                            Assert(links.SelectedIndices[0] == 1, "Down did not select the next link.");
                            Assert(press(Keys.Control | Keys.C) && copied == second, "Ctrl+C did not copy the exact selected URL.");
                            opened = null;
                            PressPreviewKey(links, Keys.Enter);
                            Assert(opened != null && opened.AbsoluteUri == second && form.Visible, "Enter did not open the selected link and keep F4 open.");
                            PressPreviewKey(links, Keys.Apps);
                            var menu = links.ContextMenuStrip;
                            Assert(menu.Visible && menu.Items.Count == 2 && menu.Items[0].Text.StartsWith("&Copy Link") && menu.Items[1].Text.StartsWith("&Open Link"),
                                "The Application key did not expose the link commands.");
                            copied = null;
                            menu.Items[0].PerformClick();
                            Assert(copied == second, "The link context menu did not act on the selected row.");
                            menu.Close();
                            links.Focus();
                            PressPreviewKey(links, Keys.Tab);
                            var metadata = lists.Single(list => list.AccessibleName == "Entry details");
                            Assert(metadata.Focused && ContextHelp.ControlName(metadata) == "Name" &&
                                   ContextHelp.Description(metadata).Contains("label assigned"), "The first detail did not expose its own F1 help.");
                            PressPreviewKey(metadata, Keys.Down);
                            Assert(ContextHelp.ControlName(metadata) == "Device" && ContextHelp.Description(metadata).Contains("device that recorded") &&
                                   !ContextHelp.Description(metadata).Contains("Private"), "Details help did not follow the selected property or exposed its value.");
                    }
                    catch (Exception error)
                    {
                        failure = error;
                    }
                    finally
                    {
                        form.Close();
                    }
                }));
                form.ShowDialog();
                if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
            }
        }

        private static void PressPreviewKey(Control control, Keys key)
        {
            Assert(QueuedCopyTimingWindow.PostMessage(control.Handle, 0x0100, (IntPtr)key, IntPtr.Zero), "Could not post the key down message.");
            Assert(QueuedCopyTimingWindow.PostMessage(control.Handle, 0x0101, (IntPtr)key, IntPtr.Zero), "Could not post the key up message.");
            Application.DoEvents();
        }

        private static void ClipboardTextFieldsUseNativeWordNavigation()
        {
            const string text = "First word https://example.org/article";
            var richText = new RichTextPayload
            {
                Version = 1,
                RtfBase64 = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(@"{\rtf1 First word https://example.org/article}")),
                PreferredFormat = "Rtf"
            };
            using (var preview = new TextViewerForm(text))
            using (var richPreview = new TextViewerForm("Clipman Entry Text", text, "Clipboard entry text", "", false, null, richText))
            using (var properties = new EntryPropertiesForm(new ClipEntry { Text = text }, false, null, null, false))
            {
                var plainField = preview.Controls.OfType<TableLayoutPanel>().Single().Controls.OfType<TextBox>().Single();
                var richField = richPreview.Controls.OfType<TableLayoutPanel>().Single().Controls.OfType<RichTextBox>().Single();
                var editor = properties.Controls.OfType<TextBox>().Single(control => control.AccessibleName == "Clipboard text");
                var onKeyDown = typeof(Control).GetMethod("OnKeyDown", BindingFlags.Instance | BindingFlags.NonPublic);
                foreach (var field in new TextBoxBase[] { plainField, richField, editor })
                {
                    foreach (var chord in new[] { Keys.Control | Keys.Left, Keys.Control | Keys.Right,
                        Keys.Control | Keys.Shift | Keys.Left, Keys.Control | Keys.Shift | Keys.Right })
                    {
                        var key = new KeyEventArgs(chord);
                        onKeyDown.Invoke(field, new object[] { key });
                        Assert(!key.Handled && !key.SuppressKeyPress,
                            field.AccessibleName + " intercepted native Windows word navigation for " + chord + ".");
                    }
                }
            }
        }

        private static void LinkLabelsRemoveUnsafeUnicode()
        {
            var unsafeText = "Alpha\u200BBeta\uD800\uFFFD\u0000Gamma\u2028Delta\u2029Epsilon \uD83D\uDE00";
            const string expected = "AlphaBeta Gamma Delta Epsilon \uD83D\uDE00";
            var offline = LinkPresentation.SanitizeLabel(unsafeText, 200);
            var title = LinkTitleFetcher.SanitizeTitle(unsafeText);
            Assert(offline == expected, "Offline label sanitization produced an unexpected value: " + offline);
            Assert(title == expected, "Website title sanitization was not consistent with offline labels: " + title);
            Assert(!ContainsForbiddenLabelCharacter(offline), "Offline label retained a prohibited Unicode category.");
            Assert(!ContainsForbiddenLabelCharacter(title), "Website title retained a prohibited Unicode category.");
        }

        private static void WebsiteTitleSafetyDistinguishesReadableSlugs()
        {
            var readable = new Uri("https://example.org/a-long-human-readable-article-title-with-2026-and-many-words?utm_source=share");
            var readableWithArticleID = new Uri("https://nautil.us/a-new-toad-species-emerges-from-the-la-brea-tar-pits-1283396?utm_source=firefox-newtab-en-gb");
            var readableWithPrefixedArticleID = new Uri("https://www.independent.co.uk/news/science/monkeys-primates-friendships-animals-b3028129.html?utm_source=firefox-newtab-en-gb");
            var opaque = new Uri("https://example.org/download/Az19Qw82Er73Ty64Ui50Op21Lm98Qr76");
            var uuid = new Uri("https://example.org/download/550e8400-e29b-41d4-a716-446655440000");
            var reset = new Uri("https://example.org/page?reset_token=value");
            Assert(!LinkTitleFetcher.IsCapabilityUrl(readable), "A readable article slug was mistaken for a private capability URL.");
            Assert(!LinkTitleFetcher.IsCapabilityUrl(readableWithArticleID), "A readable article slug with a numeric article ID was mistaken for a private capability URL.");
            Assert(!LinkTitleFetcher.IsCapabilityUrl(readableWithPrefixedArticleID), "A readable article filename with a prefixed numeric ID was mistaken for a private capability URL.");
            Assert(LinkTitleFetcher.IsCapabilityUrl(opaque), "An uninterrupted opaque path token was accepted.");
            Assert(LinkTitleFetcher.IsCapabilityUrl(uuid), "A UUID-like path token was accepted.");
            Assert(LinkTitleFetcher.IsCapabilityUrl(reset), "A reset-token query was accepted.");
        }

        private static void ExplicitWebsiteTitleRequestsAllowSensitiveLookingPublicLinks()
        {
            string reason;
            Assert(LinkTitleFetcher.CanOfferExplicit(new Uri("https://example.org/download/file.7z?utm_source=newsletter&session_token=opaque"), out reason),
                "A deliberate request rejected an ordinary public link with tracking or sensitive-looking query data: " + reason);
            Assert(!LinkTitleFetcher.CanOfferExplicit(new Uri("https://user:password@example.org/file.7z"), out reason),
                "A deliberate request accepted embedded credentials.");
            Assert(!LinkTitleFetcher.CanOfferExplicit(new Uri("https://example.org:8443/file.7z"), out reason),
                "A deliberate request accepted a non-standard port.");
            Assert(!LinkTitleFetcher.CanOfferExplicit(new Uri("https://127.0.0.1/file.7z"), out reason),
                "A deliberate request accepted a loopback destination.");
        }

        private static void DownloadLinksProvidePersistentFallbackName()
        {
            var uri = new Uri("https://3.onj.me/bbcip/Inside%20No.%209.7z");
            Assert(LinkPresentation.OfflineLabel(uri) == "Inside No. 9.7z",
                "The filename-derived fallback name was not preserved exactly.");
        }

        private static void ImagePreviewIsKeyboardFocusable()
        {
            using (var image = new Bitmap(12, 34))
            using (var form = new Form())
            using (var preview = new FocusableImagePreview(image, "Image preview, receipt.png, 12 by 34 pixels", "image/png."))
            {
                form.ShowInTaskbar = false;
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(-32000, -32000);
                form.Controls.Add(preview);
                preview.Dock = DockStyle.Fill;
                form.Show();
                Application.DoEvents();
                preview.Select();
                Application.DoEvents();
                Assert(preview.TabStop && preview.CanSelect && preview.Focused, "The image preview cannot receive keyboard focus.");
                Assert(preview.AccessibilityObject.Role == AccessibleRole.Graphic, "The image preview does not expose a graphic role.");
                Assert(preview.AccessibilityObject.Name == "Image preview, receipt.png, 12 by 34 pixels",
                    "The image preview accessible name does not expose its name and dimensions.");
                form.Close();
            }
        }

        private static void EmbeddedImageClipboardIncludesExplorerFileDrop()
        {
            var directory = Path.Combine(Path.GetTempPath(), "ClipmanWindowsRegression-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var capturedUtc = new DateTime(2026, 8, 2, 13, 5, 6, DateTimeKind.Utc);
            byte[] png;
            using (var image = new Bitmap(2, 3))
            using (var stream = new MemoryStream())
            {
                image.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
                png = stream.ToArray();
            }
            var payload = new RichTextPayload
            {
                Version = 1,
                HtmlFragment = RichImageData.BuildHtml(png, "image/png", "Clipboard image.png", "Image: Clipboard image.png"),
                PreferredFormat = "Html"
            };
            var entry = new ClipEntry
            {
                Text = RichImageData.FallbackText("Clipboard image.png", png),
                SourceMachine = "Studio/PC:*?",
                CreatedUnixMs = TimeUtil.ToUnixMs(capturedUtc),
                RichText = payload
            };
            var data = new DataObject();
            try
            {
                RichTextData.AddToDataObject(data, payload, entry, directory, new DateTime(2026, 8, 2, 14, 5, 6, DateTimeKind.Utc));

                Assert(data.GetDataPresent(DataFormats.Bitmap, false), "The ordinary image clipboard representation was lost.");
                Assert(data.GetDataPresent(DataFormats.Html, false), "The rich HTML clipboard representation was lost.");
                Assert(data.GetDataPresent(DataFormats.FileDrop, false), "The Explorer file-drop representation is missing.");
                var files = data.GetFileDropList();
                Assert(files.Count == 1, "CF_HDROP did not expose exactly one managed image path.");
                var path = files[0];
                Assert(File.ReadAllBytes(path).SequenceEqual(png), "The Explorer file representation did not preserve the stored PNG bytes.");
                Assert(Path.GetFileName(path) == "Clipman image 2026-08-02 14-05-06 - StudioPC.png",
                    "The Explorer filename was not stable and sanitized: " + Path.GetFileName(path));
                Assert(Math.Abs((File.GetLastWriteTimeUtc(path) - capturedUtc).TotalSeconds) < 2,
                    "The Explorer file representation did not preserve the clip's original date.");
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void EmbeddedImageFileDropCacheCleanupIsBounded()
        {
            var root = Path.Combine(Path.GetTempPath(), "ClipmanWindowsRegression-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var now = new DateTime(2026, 8, 2, 14, 5, 6, DateTimeKind.Utc);
            try
            {
                var stale = Path.Combine(root, "stale");
                Directory.CreateDirectory(stale);
                File.WriteAllBytes(Path.Combine(stale, "old.png"), new byte[] { 1 });
                Directory.SetLastWriteTimeUtc(stale, now - RichImageFileDropData.MaximumAge - TimeSpan.FromMinutes(1));

                var contents = new byte[RichImageData.MaximumStoredImageBytes];
                for (var index = 0; index < RichImageFileDropData.MaximumRetainedDirectories + 1; index++)
                {
                    RichImageFileDropData.CreateManagedFile(contents, "image-" + index + ".png", root, now);
                }

                var retained = Directory.GetDirectories(root);
                Assert(!Directory.Exists(stale), "Expired clipboard image files were not removed.");
                Assert(retained.Length <= RichImageFileDropData.MaximumRetainedDirectories,
                    "The clipboard image cache retained too many directories: " + retained.Length);
                var retainedBytes = retained.SelectMany(Directory.GetFiles).Sum(path => new FileInfo(path).Length);
                Assert(retainedBytes <= RichImageFileDropData.MaximumRetainedBytes,
                    "The clipboard image cache exceeded its byte limit: " + retainedBytes);
                Expect<ArgumentException>(() => RichImageFileDropData.CreateManagedFile(
                    new byte[RichImageData.MaximumStoredImageBytes + 1], "oversized.png", root, now));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        private static void CopiedImageFilesUseBoundedRichTextPath()
        {
            var directory = Path.Combine(Path.GetTempPath(), "ClipmanWindowsRegression-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var pngPath = Path.Combine(directory, "Holiday photo.png");
            var mismatchedPath = Path.Combine(directory, "not-really-jpeg.jpg");
            try
            {
                byte[] png;
                using (var image = new Bitmap(4, 5))
                using (var stream = new MemoryStream())
                {
                    image.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
                    png = stream.ToArray();
                }
                File.WriteAllBytes(pngPath, png);
                File.WriteAllBytes(mismatchedPath, png);

                var capture = RichImageData.CaptureFromFile(pngPath);
                Assert(capture != null, "A valid copied PNG file was not accepted.");
                RichImageInfo decoded;
                Assert(RichImageData.TryDescribe(capture.RichText, out decoded), "The copied PNG did not produce a valid embedded image.");
                using (decoded)
                {
                    Assert(decoded.FileName == "Holiday photo.png", "The copied image filename was not preserved.");
                    Assert(decoded.Data.SequenceEqual(png), "An already-compliant copied PNG was needlessly rewritten.");
                }
                Assert(RichImageData.CaptureFromFile(mismatchedPath) == null, "A mismatched image extension and payload was accepted.");
                Assert(!new AppSettings().AutoAddImageFilesToRichText, "Automatic copied-image duplication must default to off.");
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void StorageRetriesContainNetworkFailures()
        {
            var fileReloaded = false;
            var result = StorageRetryOperation.Execute(
                delegate { throw new WebException("The operation has timed out", WebExceptionStatus.Timeout); },
                delegate { fileReloaded = true; });

            Assert(!result.Succeeded, "A timed-out server reload was reported as successful.");
            Assert(fileReloaded, "A text/server timeout prevented the independent file-history retry.");
            Assert(result.Error != null && result.Error.Message.IndexOf("timed out", StringComparison.OrdinalIgnoreCase) >= 0,
                "The retry result did not retain a useful timeout explanation.");
        }

        private static void StorageRecoveryPublishesAvailabilityTransitions()
        {
            var directory = Path.Combine(Path.GetTempPath(), "ClipmanStorageState-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                using (var store = new ClipStore(Path.Combine(directory, "history.clipdb"), string.Empty, "Test device"))
                {
                    var transitions = new List<StorageStateChangedEventArgs>();
                    store.StorageStateChanged += delegate(object sender, StorageStateChangedEventArgs args)
                    {
                        transitions.Add(args);
                    };

                    store.RecordServerRetryFailure(new WebException("Temporary gateway failure", WebExceptionStatus.ProtocolError));
                    Assert(transitions.Count == 1 && transitions[0].Unavailable,
                        "Entering unavailable storage did not publish a state transition.");
                    Assert(transitions[0].Error.IndexOf("Temporary gateway failure", StringComparison.OrdinalIgnoreCase) >= 0,
                        "The unavailable transition did not retain its diagnostic reason.");

                    store.Reload();
                    Assert(transitions.Count == 2 && !transitions[1].Unavailable,
                        "Successful storage recovery did not publish an available transition.");
                    Assert(string.IsNullOrWhiteSpace(store.LastStorageError),
                        "Successful storage recovery retained the old storage error.");
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void FailedServerUploadsRecoverAndRefreshStorageState()
        {
            const string password = "server recovery test password";
            var directory = Path.Combine(Path.GetTempPath(), "ClipmanServerRecovery-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var seedPath = Path.Combine(directory, "server-seed.clipdb");
                var seed = new ClipDatabase();
                seed.Entries.Add(new ClipEntry
                {
                    Id = Guid.NewGuid().ToString("N"),
                    Text = "Existing server entry",
                    CreatedUnixMs = TimeUtil.NowUnixMs(),
                    LastUsedUnixMs = TimeUtil.NowUnixMs()
                });
                ClipDatabaseFile.SaveAtomic(seedPath, seed, password);

                using (var server = new RecoveringStorageServer(File.ReadAllBytes(seedPath)))
                using (var store = new ClipStore(Path.Combine(directory, "local-history.clipdb"), password, "Test device"))
                {
                    var unavailableSeen = false;
                    var recoveredSeen = false;
                    store.StorageStateChanged += delegate(object sender, StorageStateChangedEventArgs args)
                    {
                        if (args.Unavailable) unavailableSeen = true;
                        if (!args.Unavailable && unavailableSeen) recoveredSeen = true;
                    };

                    store.ConfigureServerStorage(true, server.Url, "test-token", string.Empty, string.Empty);
                    Assert(WaitUntil(() => store.GetServerSyncStatus().LastSuccessUnixMs > 0, 5000),
                        "The disposable server did not complete the initial synchronization.");

                    server.FailNextUpload();
                    store.AddText("Queued during outage", "KeepBoth", 100, 0);
                    Assert(unavailableSeen && !string.IsNullOrWhiteSpace(store.LastStorageError),
                        "The failed upload did not enter unavailable storage state.");

                    Assert(WaitUntil(() => server.SuccessfulUploads > 0 && string.IsNullOrWhiteSpace(store.LastStorageError), 12000),
                        "The failed upload was not retried after the server recovered.");
                    Assert(recoveredSeen,
                        "The successful retry did not publish a recovered storage transition.");

                    var recoveredPath = Path.Combine(directory, "server-recovered.clipdb");
                    File.WriteAllBytes(recoveredPath, server.Data);
                    var recovered = ClipDatabaseFile.Load(recoveredPath, password);
                    Assert(recovered.Entries.Any(entry => entry.Text == "Queued during outage"),
                        "The history entry from the failed upload never reached the recovered server.");
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static bool WaitUntil(Func<bool> condition, int timeoutMilliseconds)
        {
            var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMilliseconds);
            while (DateTime.UtcNow < deadline)
            {
                if (condition()) return true;
                Thread.Sleep(25);
            }
            return condition();
        }

        private static void ExistingInstancesHaveRecoverySignal()
        {
            Assert(!string.IsNullOrWhiteSpace(Program.RecoverEventName),
                "Existing-instance recovery does not have a named signal.");
            Assert(!string.Equals(Program.RecoverEventName, Program.ShowEventName, StringComparison.Ordinal),
                "Recovery was collapsed into the ordinary show-history signal.");
        }

        private static void PasteInputKeepsControlActiveThroughV()
        {
            var inputs = KeyboardInput.BuildControlVPasteInputs();
            var expectedInputSize = IntPtr.Size == 8 ? 40 : 28;
            Assert(System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.Input)) == expectedInputSize,
                "The Windows INPUT structure does not include the full native union layout.");
            Assert(inputs.Length == 4, "The paste chord was not emitted as one four-event input batch.");
            Assert(inputs[0].Keyboard.VirtualKey == NativeMethods.VK_CONTROL && inputs[0].Keyboard.Flags == 0,
                "Control was not pressed first.");
            Assert(inputs[1].Keyboard.VirtualKey == NativeMethods.VK_V && inputs[1].Keyboard.Flags == 0,
                "V was not pressed while Control remained down.");
            Assert(inputs[2].Keyboard.VirtualKey == NativeMethods.VK_V && inputs[2].Keyboard.Flags == NativeMethods.KEYEVENTF_KEYUP,
                "V was not released before Control.");
            Assert(inputs[3].Keyboard.VirtualKey == NativeMethods.VK_CONTROL && inputs[3].Keyboard.Flags == NativeMethods.KEYEVENTF_KEYUP,
                "Control was not released last.");
        }

        private static void CommandLineHistoryOperationsUseActiveStorageDatabase()
        {
            var directory = Path.Combine(Path.GetTempPath(), "ClipmanWindowsRegression-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var settingsStore = new SettingsStore(directory);
                var configuredPath = Path.Combine(directory, "configured-history.clipdb");
                var settings = new AppSettings { DatabasePath = configuredPath, StorageMode = "File" };
                Assert(settingsStore.EffectiveTextHistoryDatabasePath(settings) == configuredPath,
                    "File storage did not retain the configured history database path.");

                settings.StorageMode = "Server";
                var serverPath = settingsStore.EffectiveTextHistoryDatabasePath(settings);
                Assert(!string.Equals(serverPath, configuredPath, StringComparison.OrdinalIgnoreCase),
                    "Server storage incorrectly selected the configured file-storage database.");
                Assert(serverPath.EndsWith(Path.Combine("ServerCache", Environment.MachineName, "clipman-history.clipdb"), StringComparison.OrdinalIgnoreCase),
                    "Server storage selected an unexpected cache database path: " + serverPath);
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void SendToAcceptsKnownExtensionlessTextFiles()
        {
            Assert(Program.IsSupportedTextFile("README"), "An extensionless README should be accepted by Send To.");
            Assert(Program.IsSupportedTextFile("license"), "An extensionless LICENSE should be accepted by Send To.");
            Assert(Program.IsSupportedTextFile("notes.txt"), "A .txt file should be accepted by Send To.");
            Assert(!Program.IsSupportedTextFile("unknown-extensionless-file"),
                "An arbitrary extensionless file should not be assumed to contain text.");

            var directory = Path.Combine(Path.GetTempPath(), "ClipmanWindowsRegression-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var databasePath = Path.Combine(directory, "history.clipdb");
                var files = new Dictionary<string, string>
                {
                    { "README", "Extensionless readme content" },
                    { "notes.txt", "Plain text content" },
                    { "notes.md", "Markdown content" }
                };
                var import = typeof(Program).GetMethod("ImportFile", BindingFlags.Static | BindingFlags.NonPublic);
                Assert(import != null, "The Send To import entry point could not be found.");
                var settings = new AppSettings { DuplicateMode = "MoveToTop", MaxHistoryEntries = 100, MaxHistoryDays = 0 };
                using (var store = new ClipStore(databasePath, string.Empty))
                {
                    foreach (var pair in files)
                    {
                        var path = Path.Combine(directory, pair.Key);
                        File.WriteAllText(path, pair.Value);
                        var imported = (ClipEntry)import.Invoke(null, new object[] { store, path, settings });
                        Assert(imported != null, "Send To rejected " + pair.Key + ".");
                    }

                    var importedText = new HashSet<string>(store.GetEntries().Select(entry => entry.Text), StringComparer.Ordinal);
                    foreach (var expected in files.Values)
                    {
                        Assert(importedText.Contains(expected), "Send To did not persist expected text: " + expected);
                    }
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void RunningHistoryReloadsExplicitExternalChanges()
        {
            var directory = Path.Combine(Path.GetTempPath(), "ClipmanWindowsRegression-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var databasePath = Path.Combine(directory, "history.clipdb");
                using (var runningStore = new ClipStore(databasePath, string.Empty))
                {
                    using (var commandStore = new ClipStore(databasePath, string.Empty))
                    {
                        commandStore.AddText("Explicit external import", "MoveToTop", 100, 0);
                    }

                    runningStore.ReloadExternalChangeAndSync();
                    Assert(runningStore.GetEntries().Any(entry => entry.Text == "Explicit external import"),
                        "The running store did not ingest a command-line history change.");
                    Assert(!runningStore.LastChangeWasExternal,
                        "A same-device command-line addition was incorrectly reported as a remote change.");
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void CommandLineEntriesRetainConfiguredDeviceIdentity()
        {
            var directory = Path.Combine(Path.GetTempPath(), "ClipmanWindowsRegression-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var databasePath = Path.Combine(directory, "history.clipdb");
                using (var store = new ClipStore(databasePath, string.Empty, "Configured device"))
                {
                    var local = store.AddText("Command-line device identity", "MoveToTop", 100, 0);
                    Assert(local != null &&
                        local.Text == "Command-line device identity" &&
                        local.SourceMachine == "Configured device",
                        "A command-line entry was not attributed to the configured device.");
                    Assert(store.GetNewestRemoteEntry("Configured device") == null,
                        "A command-line entry from this device was incorrectly classified as remote.");
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void CommandLineClipboardHandoffIsBounded()
        {
            var directory = Path.Combine(Path.GetTempPath(), "ClipmanWindowsRegression-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var path = Path.Combine(directory, "pending-command-entry.json");
                InstanceStateStore.PublishPendingCommandEntry(path, "exact-entry-id");
                Assert(InstanceStateStore.TakePendingCommandEntry(path, 60000) == "exact-entry-id",
                    "The command handoff did not return the exact imported entry ID.");
                Assert(!File.Exists(path), "The command handoff was not consumed after being read.");
                Assert(InstanceStateStore.TakePendingCommandEntry(path, 60000) == string.Empty,
                    "A consumed command handoff was returned more than once.");

                JsonUtil.SaveAtomic(path, new PendingCommandEntry
                {
                    EntryId = "stale-entry-id",
                    CreatedAtUtcMs = TimeUtil.NowUnixMs() - 60001
                });
                Assert(InstanceStateStore.TakePendingCommandEntry(path, 60000) == string.Empty,
                    "An expired command handoff was accepted.");
                Assert(!File.Exists(path), "An expired command handoff was not cleaned up.");
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void ChannelIdentityMatchesCrossClientFixture()
        {
            Assert(ServerDatabaseIdentity.FromTokenAndPassword("example-token", "example-password") == "l4GLcFU7RrlmkGXoRyQ7-zVG5D5S0VmfwO6-dGNmebU",
                "The existing database identity derivation regressed.");
            Assert(ServerDatabaseIdentity.SyncRulesFromTokenAndPassword("example-token", "example-password") == "j5Z6kOIWgsJMqS0IRzNJEq38aqJ-iA8e6yzyX0W71WQ",
                "The sync rules identity derivation did not match the cross-client fixture.");
            Assert(ServerDatabaseIdentity.ChannelFromTokenAndPassword("example-token", "example-password", "work") == "F0MZBlui50Vd37JVf-JcvOWvoHV71IDlQE5OnfVBKeA",
                "The \"work\" channel identity derivation did not match the cross-client fixture.");
            Assert(ServerDatabaseIdentity.ChannelFromTokenAndPassword("example-token", "example-password", "desktop only") == "02tgOt5QC_sWY2RmoI2pqII9MocLQ7-XIMHaSRVBE1o",
                "The \"desktop only\" channel identity derivation did not match the cross-client fixture.");
            Assert(ServerDatabaseIdentity.ChannelFromTokenAndPassword("", "example-password", "work") == string.Empty,
                "A blank server token should yield an empty channel identity.");
            Assert(ServerDatabaseIdentity.ChannelFromTokenAndPassword("example-token", "", "work") == string.Empty,
                "A blank history password should yield an empty channel identity.");
            Assert(ServerDatabaseIdentity.SyncRulesFromTokenAndPassword("", "example-password") == string.Empty,
                "A blank server token should yield an empty sync rules identity.");
            Assert(ServerDatabaseIdentity.SyncRulesFromTokenAndPassword("example-token", "") == string.Empty,
                "A blank history password should yield an empty sync rules identity.");
        }

        // The reduced expectation shape recorded in the fixture corpus
        // (ClipmanCli/testdata/fixtures/README.md). Property names match the
        // JSON keys exactly because JavaScriptSerializer maps them literally.
        private sealed class FixtureViewEntry
        {
            public string id { get; set; }
            public string text { get; set; }
            public string name { get; set; }
            public string group { get; set; }
            public string sourceMachine { get; set; }
            public long createdUnixMs { get; set; }
            public long lastUsedUnixMs { get; set; }
            public bool pinned { get; set; }
            public bool isTemplate { get; set; }
            public long manualOrder { get; set; }
            public bool hasRichText { get; set; }
        }

        private sealed class FixtureExpectedView
        {
            public int version { get; set; }
            public long updatedUnixMs { get; set; }
            public List<FixtureViewEntry> entries { get; set; }
            public List<object> deleted { get; set; }
        }

        private static string FindGoSyncRulesFixtureDirectory()
        {
            var root = Environment.GetEnvironmentVariable("CLIPMAN_REPO_ROOT");
            if (!string.IsNullOrEmpty(root))
            {
                var fromRoot = Path.Combine(Path.Combine(Path.Combine(root, "ClipmanCli"), "testdata"), Path.Combine("fixtures", "go"));
                if (Directory.Exists(fromRoot)) return fromRoot;
            }
            var probe = Environment.CurrentDirectory;
            while (!string.IsNullOrEmpty(probe))
            {
                var candidate = Path.Combine(Path.Combine(Path.Combine(probe, "ClipmanCli"), "testdata"), Path.Combine("fixtures", "go"));
                if (Directory.Exists(candidate)) return candidate;
                probe = Path.GetDirectoryName(probe);
            }
            return null;
        }

        // Task 6.1 of the sync rules plan: decode the blobs the Go reference
        // implementation generated, apply this client's own subscription and
        // merge logic for device Jeff-iPhone (subscribed to the work channel
        // only), and compare the assembled view against expected-view.json.
        // A failure here is a real cross-device sync break, not a style
        // disagreement.
        private static void GoSyncRulesFixtureCorpusDecodesIntoExpectedView()
        {
            var directory = FindGoSyncRulesFixtureDirectory();
            Assert(directory != null,
                "The go-reference sync rules fixture corpus was not found; set CLIPMAN_REPO_ROOT or run from the repository.");

            var password = "example-password";
            var rules = ClipDatabaseFile.Load<SyncRulesDocument>(Path.Combine(directory, "sync-rules.clipdb"), password);
            Assert(rules != null && rules.Clipman == "sync-rules" && rules.Enabled,
                "The rules blob did not decode into an enabled sync-rules document.");
            Assert(SyncRuleEngine.Validate(rules) == null, "The fixture rules document failed validation.");

            var subscribed = SyncRuleEngine.SubscribedChannels(rules, "Jeff-iPhone");
            Assert(subscribed != null && subscribed.Count == 1 && subscribed.Contains("work"),
                "Jeff-iPhone must subscribe to the work channel and nothing else.");

            var core = ClipDatabaseFile.Load(Path.Combine(directory, "core.clipdb"), password);
            var work = ClipDatabaseFile.Load(Path.Combine(directory, "channel-work.clipdb"), password);
            var images = ClipDatabaseFile.Load(Path.Combine(directory, "channel-images.clipdb"), password);
            Assert(core.Entries.Count > 0 && work.Entries.Count > 0 && images.Entries.Count > 0,
                "Every fixture channel blob must decode to at least one entry.");

            // Assemble the subscribed view and retain each entry's channel so
            // the same channel-local ordering pass used by ClipStore can form
            // the combined manual sequence.
            var view = new ClipDatabase();
            SyncConflictResolver.MergeInto(view, core);
            SyncConflictResolver.MergeInto(view, work);
            var owners = view.Entries
                .Select(e => e.Group == "Work" || e.Group == "Standup" ? "work" : string.Empty)
                .ToList();
            var applyOrder = typeof(ClipStore).GetMethod(
                "ApplyCombinedManualOrder",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert(applyOrder != null, "The channel-local manual-order assembler was not found.");
            view.Entries = (List<ClipEntry>)applyOrder.Invoke(null, new object[] { view.Entries, owners });

            var serializer = new System.Web.Script.Serialization.JavaScriptSerializer();
            var expected = serializer.Deserialize<FixtureExpectedView>(
                File.ReadAllText(Path.Combine(directory, "expected-view.json")));
            Assert(expected != null && expected.entries != null, "expected-view.json did not parse.");

            var actual = view.Entries.OrderBy(e => e.Id, StringComparer.Ordinal).ToList();
            Assert(actual.Count == expected.entries.Count,
                "The assembled view holds " + actual.Count.ToString(CultureInfo.InvariantCulture) +
                " entries, but the fixture expects " + expected.entries.Count.ToString(CultureInfo.InvariantCulture) + ".");
            for (var index = 0; index < actual.Count; index++)
            {
                var got = actual[index];
                var want = expected.entries[index];
                Assert(got.Id == want.id, "View entry " + want.id + " is missing or out of order.");
                Assert(got.Text == want.text, "View entry " + want.id + " text mismatch.");
                Assert((got.Name ?? string.Empty) == want.name, "View entry " + want.id + " name mismatch.");
                Assert((got.Group ?? string.Empty) == want.group, "View entry " + want.id + " group mismatch.");
                Assert((got.SourceMachine ?? string.Empty) == want.sourceMachine, "View entry " + want.id + " source device mismatch.");
                Assert(got.CreatedUnixMs == want.createdUnixMs, "View entry " + want.id + " created timestamp mismatch.");
                Assert(got.LastUsedUnixMs == want.lastUsedUnixMs, "View entry " + want.id + " last-used timestamp mismatch.");
                Assert(got.Pinned == want.pinned, "View entry " + want.id + " pinned mismatch.");
                Assert(got.IsTemplate == want.isTemplate, "View entry " + want.id + " template mismatch.");
                Assert(got.ManualOrder == want.manualOrder, "View entry " + want.id + " manual order mismatch.");
                Assert((got.RichText != null) == want.hasRichText, "View entry " + want.id + " rich text presence mismatch.");
            }
            Assert((view.DeletedEntries == null ? 0 : view.DeletedEntries.Count) == (expected.deleted == null ? 0 : expected.deleted.Count),
                "The assembled view's tombstone count does not match the fixture.");

            // The images channel is unsubscribed: none of its entries may
            // appear in the view.
            foreach (var entry in images.Entries)
            {
                var identifier = entry.Id;
                Assert(!view.Entries.Any(e => string.Equals(e.Id, identifier, StringComparison.OrdinalIgnoreCase)),
                    "An unsubscribed channel's entry leaked into the view.");
            }
        }

        private static void SyncRuleChannelKeyGrammar()
        {
            Assert(SyncRuleEngine.ChannelKey("Work ") == "work", "Trailing whitespace and casing should normalize to the channel key.");
            Assert(SyncRuleEngine.ChannelKey("Desktop Only") == "desktop only", "Internal spaces should be preserved and lowercased.");
            Assert(SyncRuleEngine.ChannelKey("-bad") == string.Empty, "A leading dash should not produce a valid channel key.");
            Assert(SyncRuleEngine.ChannelKey("core") == "core", "A reserved name should still produce a syntactically valid key.");

            var doc = new SyncRulesDocument();
            doc.Channels.Add(new SyncChannel { Name = "core", Route = new SyncRoute { Groups = new List<string> { "Anything" } } });
            var error = SyncRuleEngine.Validate(doc);
            Assert(error != null, "A reserved channel name should be rejected by Validate.");

            var longName = new string('a', 33);
            Assert(SyncRuleEngine.ChannelKey(longName) == string.Empty, "A 33-character channel name should exceed the grammar's length limit.");
            Assert(SyncRuleEngine.ChannelKey("café") == string.Empty, "A non-ASCII channel name should be rejected.");

            // Spaces become dashes in file names, so two keys that differ only there would share
            // one channel file.
            Assert(SyncRuleEngine.ChannelStorageName("my work") == "my-work",
                "The storage name should fold spaces to dashes.");
            var folded = new SyncRulesDocument { Enabled = true };
            folded.Channels.Add(new SyncChannel { Name = "My Work", Route = new SyncRoute { Groups = new List<string> { "A" } } });
            folded.Channels.Add(new SyncChannel { Name = "My-Work", Route = new SyncRoute { Groups = new List<string> { "B" } } });
            Assert(SyncRuleEngine.Validate(folded) != null,
                "Two channel names that fold to the same storage name should be rejected.");
            Assert(SyncRuleEngine.ChannelKey("My Work") != SyncRuleEngine.ChannelKey("My-Work"),
                "The two folded names should still be distinct channel keys.");
        }

        private static void SyncRuleRoutingFirstMatchAndAndSemantics()
        {
            var doc = new SyncRulesDocument { Enabled = true };
            doc.Channels.Add(new SyncChannel { Name = "Images", Route = new SyncRoute { Kind = "RichTextImages" } });
            doc.Channels.Add(new SyncChannel { Name = "Work", Route = new SyncRoute { Groups = new List<string> { "Work" } } });
            doc.Channels.Add(new SyncChannel { Name = "DesktopOnly", Route = new SyncRoute { SourceDevices = new List<string> { "Desktop" } } });

            var imageAndWork = new ClipEntry
            {
                Group = "Work",
                RichText = new RichTextPayload { HtmlFragment = "<img src=\"data:image/png;base64,x\">" }
            };
            Assert(SyncRuleEngine.RouteEntry(doc, imageAndWork) == "images", "The first matching channel in list order should win.");

            var workOnly = new ClipEntry { Group = "work" };
            Assert(SyncRuleEngine.RouteEntry(doc, workOnly) == "work", "Group matching should be case-insensitive.");

            var noMatch = new ClipEntry { Group = "Other", SourceMachine = "Other" };
            Assert(SyncRuleEngine.RouteEntry(doc, noMatch) == string.Empty, "An entry matching no route should route to core.");

            var disabledDoc = new SyncRulesDocument { Enabled = false };
            disabledDoc.Channels.Add(new SyncChannel { Name = "Images", Route = new SyncRoute { Kind = "RichTextImages" } });
            Assert(SyncRuleEngine.RouteEntry(disabledDoc, imageAndWork) == string.Empty, "A disabled rules document should route everything to core.");

            var andDoc = new SyncRulesDocument { Enabled = true };
            andDoc.Channels.Add(new SyncChannel
            {
                Name = "WorkDesktop",
                Route = new SyncRoute { Groups = new List<string> { "Work" }, SourceDevices = new List<string> { "Desktop" } }
            });
            var workFromPhone = new ClipEntry { Group = "Work", SourceMachine = "Phone" };
            Assert(SyncRuleEngine.RouteEntry(andDoc, workFromPhone) == string.Empty,
                "A route with multiple conditions should require every condition to match (AND semantics).");
        }

        private static void SyncRuleSubscriptions()
        {
            var doc = new SyncRulesDocument { Enabled = true };
            doc.Channels.Add(new SyncChannel { Name = "Work", Route = new SyncRoute { Groups = new List<string> { "Work" } } });
            doc.Channels.Add(new SyncChannel { Name = "Images", Route = new SyncRoute { Kind = "RichTextImages" } });
            doc.Devices.Add(new SyncDevice { Name = "Desktop", Channels = new List<string> { "*" } });
            doc.Devices.Add(new SyncDevice { Name = "Jeff-iPhone", Channels = new List<string> { "Work" } });

            Assert(SyncRuleEngine.SubscribedChannels(doc, "Unknown-Device") == null,
                "A device not listed in the rules document should subscribe to everything (null).");

            var everything = SyncRuleEngine.SubscribedChannels(doc, "Desktop");
            Assert(everything != null && everything.Count == 2 && everything.Contains("work") && everything.Contains("images"),
                "A device with \"*\" should subscribe to every channel.");

            var explicitChannels = SyncRuleEngine.SubscribedChannels(doc, " jeff-iphone ");
            Assert(explicitChannels != null && explicitChannels.Count == 1 && explicitChannels.Contains("work"),
                "Device matching should be trimmed and case-insensitive.");
        }

        private static void SyncRulesDocumentJsonRoundTrip()
        {
            var doc = new SyncRulesDocument
            {
                Enabled = true,
                UpdatedUnixMs = 1757200000000,
                UpdatedBy = "Desktop"
            };
            doc.Channels.Add(new SyncChannel { Name = "Images", Route = new SyncRoute { Kind = "RichTextImages" } });
            doc.Channels.Add(new SyncChannel { Name = "Work", Route = new SyncRoute { Groups = new List<string> { "Work", "Standup" } } });
            doc.Channels.Add(new SyncChannel { Name = "Desktop only", Route = new SyncRoute { SourceDevices = new List<string> { "Desktop", "Work-PC" } } });
            doc.Devices.Add(new SyncDevice { Name = "Desktop", Channels = new List<string> { "*" } });
            doc.Devices.Add(new SyncDevice { Name = "Jeff-iPhone", Channels = new List<string> { "work" } });
            doc.Devices.Add(new SyncDevice { Name = "Work-PC", Channels = new List<string> { "work", "desktop only" } });

            var json = JsonUtil.SerializePretty(doc);
            var restored = JsonUtil.Deserialize<SyncRulesDocument>(json);

            Assert(restored.Clipman == "sync-rules", "The Clipman marker did not survive a JSON round trip.");
            Assert(restored.Version == 1, "The Version field did not survive a JSON round trip.");
            Assert(restored.Enabled, "The Enabled field did not survive a JSON round trip.");
            Assert(restored.UpdatedUnixMs == 1757200000000, "The UpdatedUnixMs field did not survive a JSON round trip.");
            Assert(restored.UpdatedBy == "Desktop", "The UpdatedBy field did not survive a JSON round trip.");
            Assert(restored.Channels.Count == 3, "Channels did not survive a JSON round trip.");
            Assert(restored.Channels[1].Name == "Work" && restored.Channels[1].Route.Groups.Count == 2,
                "A channel route's Groups did not survive a JSON round trip.");
            Assert(restored.Channels[2].Route.SourceDevices.Count == 2, "A channel route's SourceDevices did not survive a JSON round trip.");
            Assert(restored.Channels[0].Route.Kind == "RichTextImages", "A channel route's Kind did not survive a JSON round trip.");
            Assert(restored.Devices.Count == 3, "Devices did not survive a JSON round trip.");
            Assert(restored.Devices[2].Channels.Count == 2, "A device's Channels list did not survive a JSON round trip.");
        }

        private static void SyncRulesMergeDocumentsLastWriterWins()
        {
            var older = new SyncRulesDocument { UpdatedUnixMs = 1000, UpdatedBy = "Zeta" };
            var newer = new SyncRulesDocument { UpdatedUnixMs = 2000, UpdatedBy = "Alpha" };
            Assert(ReferenceEquals(SyncRuleEngine.MergeDocuments(older, newer), newer),
                "The document with the greater UpdatedUnixMs should win.");
            Assert(ReferenceEquals(SyncRuleEngine.MergeDocuments(newer, older), newer),
                "MergeDocuments should be symmetric on UpdatedUnixMs.");

            var tieLow = new SyncRulesDocument { UpdatedUnixMs = 1000, UpdatedBy = "Alpha" };
            var tieHigh = new SyncRulesDocument { UpdatedUnixMs = 1000, UpdatedBy = "Beta" };
            Assert(ReferenceEquals(SyncRuleEngine.MergeDocuments(tieLow, tieHigh), tieHigh),
                "A tie on UpdatedUnixMs should be broken by the greater UpdatedBy (ordinal).");
            Assert(ReferenceEquals(SyncRuleEngine.MergeDocuments(tieHigh, tieLow), tieHigh),
                "MergeDocuments should be symmetric on the UpdatedBy tiebreak.");

            Assert(ReferenceEquals(SyncRuleEngine.MergeDocuments(null, newer), newer), "A null local document should lose to a non-null remote document.");
            Assert(ReferenceEquals(SyncRuleEngine.MergeDocuments(newer, null), newer), "A null remote document should lose to a non-null local document.");
        }

        private static void SyncRulesLenientParsingAndReadOnlyDocuments()
        {
            var future = new SyncRulesDocument { Version = 2, Enabled = true };
            future.Channels.Add(new SyncChannel { Name = "core", Route = new SyncRoute { Kind = "FutureKind" } });
            Assert(SyncRuleEngine.ReadOnly(future), "A document from a future version should be read-only.");
            Assert(SyncRuleEngine.IsUsable(future), "A future-version document should be applied leniently rather than rejected.");
            Assert(SyncRuleEngine.Validate(future) != null, "Strict validation should still reject a reserved channel name.");

            var current = new SyncRulesDocument { Enabled = true };
            current.Channels.Add(new SyncChannel { Name = "core", Route = new SyncRoute { Groups = new List<string> { "x" } } });
            Assert(!SyncRuleEngine.ReadOnly(current), "A version-1 document should stay editable.");
            Assert(!SyncRuleEngine.IsUsable(current), "A version-1 document must pass strict validation to be usable.");

            var unknownKind = new SyncRulesDocument { Enabled = true };
            unknownKind.Channels.Add(new SyncChannel { Name = "Future", Route = new SyncRoute { Kind = "FutureKind" } });
            unknownKind.Channels.Add(new SyncChannel { Name = "Work", Route = new SyncRoute { Groups = new List<string> { "Work" } } });
            Assert(SyncRuleEngine.RouteEntry(unknownKind, new ClipEntry { Group = "Work" }) == "work",
                "An unrecognized route kind must never match, so a later rule still applies.");
            Assert(SyncRuleEngine.RouteEntry(unknownKind, new ClipEntry { Group = "Other" }) == string.Empty,
                "An unrecognized route kind must never match.");

            var alien = new SyncRulesDocument { Clipman = "something-else" };
            Assert(!SyncRuleEngine.IsUsable(alien), "A document with an unrecognized marker must be rejected.");
            Assert(!SyncRuleEngine.IsUsable(null), "A missing document must be rejected.");
        }

        private static string NewRegressionDirectory()
        {
            var directory = Path.Combine(Path.GetTempPath(), "ClipmanWindowsRegression-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            return directory;
        }

        private static SyncRulesDocument WorkChannelRules(string deviceName)
        {
            var doc = new SyncRulesDocument { Enabled = true };
            doc.Channels.Add(new SyncChannel { Name = "Work", Route = new SyncRoute { Groups = new List<string> { "Work" } } });
            doc.Devices.Add(new SyncDevice { Name = deviceName, Channels = new List<string> { "*" } });
            return doc;
        }

        private static void RulesRouteEntriesIntoChannelFilesOnSave()
        {
            var directory = NewRegressionDirectory();
            try
            {
                var databasePath = Path.Combine(directory, "clipman-history.clipdb");
                var channelPath = Path.Combine(directory, "clipman-channel-work.clipdb");
                using (var store = new ClipStore(databasePath, string.Empty, "Desktop"))
                {
                    Assert(store.SetSyncRules(WorkChannelRules("Desktop")) == null, "Enabling sync rules should succeed.");
                    store.AddText("Work note", "MoveToTop", 100, 0, "Work");
                    store.AddText("Plain note", "MoveToTop", 100, 0, string.Empty);

                    Assert(File.Exists(channelPath), "A routed entry did not create its channel file.");
                    var channel = ClipDatabaseFile.Load(channelPath, string.Empty);
                    Assert(channel.Entries.Count == 1 && channel.Entries[0].Text == "Work note",
                        "The work channel file did not receive exactly the routed entry.");

                    var core = ClipDatabaseFile.Load(databasePath, string.Empty);
                    Assert(core.Entries.Any(entry => entry.Text == "Plain note"), "The core file lost its unrouted entry.");
                    Assert(!core.Entries.Any(entry => entry.Text == "Work note"), "The core file kept a routed entry.");

                    var view = store.GetEntries();
                    Assert(view.Count(entry => entry.Text == "Work note") == 1,
                        "The merged view did not show the routed entry exactly once.");
                    Assert(view.Count(entry => entry.Text == "Plain note") == 1, "The merged view lost the core entry.");
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void RulesDisabledKeepsSingleDatabaseFile()
        {
            var directory = NewRegressionDirectory();
            try
            {
                var databasePath = Path.Combine(directory, "clipman-history.clipdb");
                using (var store = new ClipStore(databasePath, string.Empty, "Desktop"))
                {
                    store.AddText("Plain note", "MoveToTop", 100, 0);
                    store.AddText("Work note", "MoveToTop", 100, 0, "Work");
                    Assert(store.GetSyncRules() == null, "No sync rules document should exist by default.");
                    Assert(store.GetSyncChannelKeys().Count == 0, "No channels should exist without sync rules.");
                    Assert(!store.SyncRulesReadOnly(), "Absent sync rules should not be reported as read-only.");
                    Assert(store.GetEntries().Count == 2, "Disabled sync rules should keep every entry in the single view.");
                }

                var files = Directory.GetFiles(directory).Select(Path.GetFileName).OrderBy(name => name, StringComparer.Ordinal).ToList();
                Assert(files.Count == 1 && files[0] == "clipman-history.clipdb",
                    "Sync rules disabled must leave exactly the legacy history file, found: " + string.Join(", ", files.ToArray()));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void GroupChangeRelocatesEntryBetweenChannelFiles()
        {
            var directory = NewRegressionDirectory();
            try
            {
                var databasePath = Path.Combine(directory, "clipman-history.clipdb");
                var channelPath = Path.Combine(directory, "clipman-channel-work.clipdb");
                using (var store = new ClipStore(databasePath, string.Empty, "Desktop"))
                {
                    Assert(store.SetSyncRules(WorkChannelRules("Desktop")) == null, "Enabling sync rules should succeed.");
                    var entry = store.AddText("Movable note", "MoveToTop", 100, 0);
                    Assert(entry != null, "The relocation fixture entry was not created.");
                    Assert(ClipDatabaseFile.Load(databasePath, string.Empty).Entries.Any(item => item.Id == entry.Id),
                        "The fixture entry did not start in the core file.");

                    store.SetGroup(new[] { entry.Id }, "Work");

                    var channel = ClipDatabaseFile.Load(channelPath, string.Empty);
                    Assert(channel.Entries.Any(item => item.Id == entry.Id), "The gaining channel file did not receive the entry.");

                    var core = ClipDatabaseFile.Load(databasePath, string.Empty);
                    Assert(!core.Entries.Any(item => item.Id == entry.Id), "The losing channel file kept the relocated entry.");
                    Assert(core.DeletedEntries.Any(marker =>
                            marker.Id == entry.Id && string.IsNullOrEmpty(marker.TextHash)),
                        "The losing channel file did not receive an empty-TextHash relocation marker.");

                    Assert(store.GetEntries().Count(item => item.Id == entry.Id) == 1,
                        "The view did not show the relocated entry exactly once.");

                    store.Reload();
                    Assert(store.GetEntries().Count(item => item.Id == entry.Id) == 1,
                        "Reloading after a relocation lost or duplicated the entry.");
                    Assert(store.GetEntries().Any(item => item.Id == entry.Id && item.Group == "Work"),
                        "The relocated entry lost the group change that moved it.");

                    // A deletion is filed against the channel the entry actually lived in, or the
                    // channel would resurrect it on the next assembly.
                    store.Delete(entry.Id);
                    var channelAfterDelete = ClipDatabaseFile.Load(channelPath, string.Empty);
                    Assert(channelAfterDelete.DeletedEntries.Any(marker =>
                            marker.Id == entry.Id && !string.IsNullOrEmpty(marker.TextHash)),
                        "Deleting a channel-resident entry did not leave a tombstone in that channel.");
                    Assert(!ClipDatabaseFile.Load(databasePath, string.Empty).DeletedEntries.Any(marker =>
                            marker.Id == entry.Id && !string.IsNullOrEmpty(marker.TextHash)),
                        "A channel entry's deletion tombstone was misfiled into the core channel.");

                    store.Reload();
                    Assert(!store.GetEntries().Any(item => item.Id == entry.Id),
                        "A deleted channel entry came back after a reload.");
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static string TextHashOf(string text)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text)))
                    .Replace("-", string.Empty)
                    .ToLowerInvariant();
            }
        }

        private static void CrossChannelTombstonesSuppressOnlyMatchingText()
        {
            var directory = NewRegressionDirectory();
            try
            {
                var databasePath = Path.Combine(directory, "clipman-history.clipdb");
                var channelPath = Path.Combine(directory, "clipman-channel-work.clipdb");
                var rulesPath = Path.Combine(directory, "clipman-sync-rules.clipdb");
                ClipDatabaseFile.SaveAtomic(rulesPath, WorkChannelRules("Desktop"), string.Empty);

                var deletedAt = TimeUtil.NowUnixMs();
                var core = new ClipDatabase();
                core.DeletedEntries.Add(new DeletedClipEntry
                {
                    Id = "deletedelsewhereid",
                    TextHash = TextHashOf("Shared text"),
                    DeletedUnixMs = deletedAt,
                    SourceMachine = "Other"
                });
                core.DeletedEntries.Add(new DeletedClipEntry
                {
                    Id = "relocatedid",
                    TextHash = string.Empty,
                    DeletedUnixMs = deletedAt,
                    SourceMachine = "Other"
                });
                ClipDatabaseFile.SaveAtomic(databasePath, core, string.Empty);

                var work = new ClipDatabase();
                work.Entries.Add(new ClipEntry
                {
                    Id = "suppressedid",
                    Text = "Shared text",
                    Group = "Work",
                    CreatedUnixMs = deletedAt - 1000,
                    LastUsedUnixMs = deletedAt - 1000,
                    ModifiedUnixMs = deletedAt - 1000
                });
                work.Entries.Add(new ClipEntry
                {
                    Id = "relocatedid",
                    Text = "Relocated text",
                    Group = "Work",
                    CreatedUnixMs = deletedAt - 1000,
                    LastUsedUnixMs = deletedAt - 1000,
                    ModifiedUnixMs = deletedAt - 1000
                });
                ClipDatabaseFile.SaveAtomic(channelPath, work, string.Empty);

                using (var store = new ClipStore(databasePath, string.Empty, "Desktop"))
                {
                    var view = store.GetEntries();
                    Assert(!view.Any(entry => entry.Id == "suppressedid"),
                        "A non-empty TextHash tombstone did not suppress matching text in another channel.");
                    Assert(view.Any(entry => entry.Id == "relocatedid"),
                        "A relocation marker must never suppress a live entry with the same id in another channel.");
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void UnsubscribedChannelFileIsNotLoadedIntoView()
        {
            var directory = NewRegressionDirectory();
            try
            {
                var databasePath = Path.Combine(directory, "clipman-history.clipdb");
                var doc = new SyncRulesDocument { Enabled = true };
                doc.Channels.Add(new SyncChannel { Name = "Work", Route = new SyncRoute { Groups = new List<string> { "Work" } } });
                doc.Channels.Add(new SyncChannel { Name = "Images", Route = new SyncRoute { Kind = "RichTextImages" } });
                doc.Devices.Add(new SyncDevice { Name = "Limited-PC", Channels = new List<string> { "work" } });

                using (var store = new ClipStore(databasePath, string.Empty, "Limited-PC"))
                {
                    Assert(store.SetSyncRules(doc) == null, "Enabling a restricted subscription should succeed.");
                    store.AddText("Work note", "MoveToTop", 100, 0, "Work");

                    var images = new ClipDatabase();
                    images.Entries.Add(new ClipEntry
                    {
                        Id = "unsubscribedentryid",
                        Text = "Image entry",
                        CreatedUnixMs = TimeUtil.NowUnixMs(),
                        LastUsedUnixMs = TimeUtil.NowUnixMs(),
                        ModifiedUnixMs = TimeUtil.NowUnixMs()
                    });
                    ClipDatabaseFile.SaveAtomic(Path.Combine(directory, "clipman-channel-images.clipdb"), images, string.Empty);

                    store.Reload();
                    Assert(!store.GetEntries().Any(entry => entry.Text == "Image entry"),
                        "An unsubscribed channel file leaked into the merged view.");
                    Assert(store.GetEntries().Any(entry => entry.Text == "Work note"),
                        "A subscribed channel file was dropped from the merged view.");
                    Assert(store.GetSyncChannelKeys().Count == 2,
                        "Channel keys should list every channel in the rules document.");
                    Assert(File.Exists(Path.Combine(directory, "clipman-channel-images.clipdb")),
                        "An unsubscribed channel file must never be removed.");
                    var untouched = ClipDatabaseFile.Load(Path.Combine(directory, "clipman-channel-images.clipdb"), string.Empty);
                    Assert(untouched.Entries.Count == 1, "An unsubscribed channel file must never be rewritten from the view.");
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void DirtyHashSkipsRewritingUntouchedChannelFiles()
        {
            var directory = NewRegressionDirectory();
            try
            {
                var databasePath = Path.Combine(directory, "clipman-history.clipdb");
                var channelPath = Path.Combine(directory, "clipman-channel-work.clipdb");
                using (var store = new ClipStore(databasePath, string.Empty, "Desktop"))
                {
                    Assert(store.SetSyncRules(WorkChannelRules("Desktop")) == null, "Enabling sync rules should succeed.");
                    store.AddText("Work note", "MoveToTop", 100, 0, "Work");
                    var plain = store.AddText("Plain note", "MoveToTop", 100, 0);
                    Assert(plain != null, "The core fixture entry was not created.");
                    Assert(File.Exists(channelPath), "The channel file was not created before the dirty-hash check.");

                    var before = File.GetLastWriteTimeUtc(channelPath);
                    System.Threading.Thread.Sleep(60);
                    store.SetName(plain.Id, "Renamed");

                    Assert(File.GetLastWriteTimeUtc(channelPath) == before,
                        "A channel with unchanged content was rewritten by an unrelated save.");
                    Assert(store.LastChannelWriteOrder().Contains(string.Empty),
                        "The core channel should still have been written by the save that changed it.");
                    Assert(!store.LastChannelWriteOrder().Contains("work"),
                        "An unchanged channel must not be committed.");
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void RelocationWritesTargetFileBeforeSource()
        {
            var directory = NewRegressionDirectory();
            try
            {
                var databasePath = Path.Combine(directory, "clipman-history.clipdb");
                using (var store = new ClipStore(databasePath, string.Empty, "Desktop"))
                {
                    Assert(store.SetSyncRules(WorkChannelRules("Desktop")) == null, "Enabling sync rules should succeed.");
                    var entry = store.AddText("Movable note", "MoveToTop", 100, 0);
                    store.SetGroup(new[] { entry.Id }, "Work");

                    var order = store.LastChannelWriteOrder();
                    var target = order.IndexOf("work");
                    var source = order.LastIndexOf(string.Empty);
                    Assert(target >= 0, "The gaining channel was not committed during a relocation.");
                    Assert(source >= 0, "The losing channel was not rewritten during a relocation.");
                    Assert(target < source,
                        "A relocation must commit the gaining channel before the losing channel drops the entry.");
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void SyncRulesRoundTripThroughStore()
        {
            var directory = NewRegressionDirectory();
            try
            {
                var databasePath = Path.Combine(directory, "clipman-history.clipdb");
                var rulesPath = Path.Combine(directory, "clipman-sync-rules.clipdb");
                using (var store = new ClipStore(databasePath, string.Empty, "Desktop"))
                {
                    Assert(store.SetSyncRules(WorkChannelRules("Desktop")) == null, "Enabling sync rules should succeed.");
                    Assert(File.Exists(rulesPath), "The rules document was not persisted beside the history file.");

                    var restored = store.GetSyncRules();
                    Assert(restored != null && restored.Enabled, "The stored rules document did not round trip.");
                    Assert(restored.Channels.Count == 1 && restored.Channels[0].Name == "Work",
                        "The stored rules document lost its channel.");
                    Assert(restored.UpdatedBy == "Desktop", "SetSyncRules should stamp the editing device.");
                    Assert(!ReferenceEquals(restored, store.GetSyncRules()), "GetSyncRules should return a deep copy.");
                    restored.Channels.Clear();
                    Assert(store.GetSyncChannelKeys().Count == 1, "Mutating the returned copy must not affect the store.");
                    Assert(store.GetSyncChannelKeys()[0] == "work", "Channel keys should be normalized.");
                    Assert(!store.SyncRulesReadOnly(), "A version-1 rules document should stay editable.");

                    var reserved = new SyncRulesDocument { Enabled = true };
                    reserved.Channels.Add(new SyncChannel { Name = "core", Route = new SyncRoute { Groups = new List<string> { "x" } } });
                    Assert(store.SetSyncRules(reserved) != null, "A reserved channel name should be rejected by the store.");
                    Assert(store.GetSyncChannelKeys().Count == 1, "A rejected edit must not replace the stored rules.");
                }

                var future = new SyncRulesDocument { Version = 2, Enabled = true };
                future.Channels.Add(new SyncChannel { Name = "Work", Route = new SyncRoute { Groups = new List<string> { "Work" } } });
                ClipDatabaseFile.SaveAtomic(rulesPath, future, string.Empty);
                using (var store = new ClipStore(databasePath, string.Empty, "Desktop"))
                {
                    Assert(store.SyncRulesReadOnly(), "A future-version rules document must be treated as read-only.");
                    Assert(store.SetSyncRules(WorkChannelRules("Desktop")) != null,
                        "A read-only rules document must not be rewritten by this client.");
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void RouteStopsAtUnresolvableFirstMatch()
        {
            // Only a future-version document can carry a channel whose name yields no key, so the
            // case is built at Version 2.
            const string unresolvableName = "Café";
            Assert(SyncRuleEngine.ChannelKey(unresolvableName) == string.Empty,
                "The fixture channel name must be unresolvable or this test proves nothing.");

            var doc = new SyncRulesDocument { Version = 2, Enabled = true };
            doc.Channels.Add(new SyncChannel
            {
                Name = unresolvableName,
                Route = new SyncRoute { Groups = new List<string> { "Work" } }
            });
            doc.Channels.Add(new SyncChannel
            {
                Name = "Work",
                Route = new SyncRoute { Groups = new List<string> { "Work" } }
            });

            Assert(SyncRuleEngine.RouteEntry(doc, new ClipEntry { Group = "Work" }) == string.Empty,
                "Routing must stop at the first matching route and fall to core when its key is unresolvable.");
            Assert(SyncRuleEngine.RouteEntry(doc, new ClipEntry { Group = "Other" }) == string.Empty,
                "An entry matching no route should still live in core.");

            var resolvableFirst = new SyncRulesDocument { Version = 2, Enabled = true };
            resolvableFirst.Channels.Add(new SyncChannel
            {
                Name = "Work",
                Route = new SyncRoute { Groups = new List<string> { "Work" } }
            });
            resolvableFirst.Channels.Add(new SyncChannel
            {
                Name = unresolvableName,
                Route = new SyncRoute { Groups = new List<string> { "Work" } }
            });
            Assert(SyncRuleEngine.RouteEntry(resolvableFirst, new ClipEntry { Group = "Work" }) == "work",
                "A resolvable first match should still win normally.");
        }

        private static void ReadOnlyRulesNeverRelocateResidentEntries()
        {
            var directory = NewRegressionDirectory();
            try
            {
                var databasePath = Path.Combine(directory, "clipman-history.clipdb");
                var workPath = Path.Combine(directory, "clipman-channel-work.clipdb");
                var archivePath = Path.Combine(directory, "clipman-channel-archive.clipdb");
                var rulesPath = Path.Combine(directory, "clipman-sync-rules.clipdb");

                var doc = new SyncRulesDocument { Version = 2, Enabled = true };
                doc.Channels.Add(new SyncChannel { Name = "Work", Route = new SyncRoute { Groups = new List<string> { "Work" } } });
                doc.Channels.Add(new SyncChannel { Name = "Archive", Route = new SyncRoute { Groups = new List<string> { "Archive" } } });
                doc.Devices.Add(new SyncDevice { Name = "Desktop", Channels = new List<string> { "*" } });
                ClipDatabaseFile.SaveAtomic(rulesPath, doc, string.Empty);

                // Resident in the work channel but grouped so the rules would route it to archive.
                ClipDatabaseFile.SaveAtomic(
                    workPath,
                    SingleEntryDatabase("residentmisroutedid", "Resident note", "Archive"),
                    string.Empty);

                using (var store = new ClipStore(databasePath, string.Empty, "Desktop"))
                {
                    Assert(store.SyncRulesReadOnly(), "A version-2 document should be read-only.");
                    Assert(store.GetEntries().Any(entry => entry.Id == "residentmisroutedid"),
                        "The resident fixture entry was not loaded into the view.");

                    var captured = store.AddText("New archive note", "MoveToTop", 100, 0, "Archive");
                    Assert(captured != null, "The new capture was not created.");

                    var work = ClipDatabaseFile.Load(workPath, string.Empty);
                    Assert(work.Entries.Any(entry => entry.Id == "residentmisroutedid"),
                        "A read-only document must leave a resident entry in the channel it already lives in.");
                    Assert(!work.DeletedEntries.Any(marker => marker.Id == "residentmisroutedid"),
                        "A read-only document must not write a relocation marker.");

                    var archive = ClipDatabaseFile.Load(archivePath, string.Empty);
                    Assert(!archive.Entries.Any(entry => entry.Id == "residentmisroutedid"),
                        "A read-only document must not migrate a resident entry to its would-be target.");
                    Assert(archive.Entries.Any(entry => entry.Id == captured.Id),
                        "A new capture must still be routed under a read-only document.");

                    Assert(store.GetEntries().Count(entry => entry.Id == "residentmisroutedid") == 1,
                        "The view lost or duplicated the resident entry.");

                    store.Reload();
                    Assert(store.GetEntries().Count(entry => entry.Id == "residentmisroutedid") == 1,
                        "Reloading under a read-only document lost or duplicated the resident entry.");
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static ClipDatabase SingleEntryDatabase(string id, string text, string group)
        {
            var now = TimeUtil.NowUnixMs();
            var database = new ClipDatabase();
            database.Entries.Add(new ClipEntry
            {
                Id = id,
                Text = text,
                Group = group,
                CreatedUnixMs = now,
                LastUsedUnixMs = now,
                ModifiedUnixMs = now
            });
            return database;
        }

        private static void ChannelConflictCopiesAreMergedIntoTheChannelFile()
        {
            var directory = NewRegressionDirectory();
            try
            {
                var databasePath = Path.Combine(directory, "clipman-history.clipdb");
                var conflictPath = Path.Combine(directory, "clipman-channel-work-OTHER-PC.clipdb");
                using (var store = new ClipStore(databasePath, string.Empty, "Desktop"))
                {
                    Assert(store.SetSyncRules(WorkChannelRules("Desktop")) == null, "Enabling sync rules should succeed.");
                    store.AddText("Work note", "MoveToTop", 100, 0, "Work");

                    ClipDatabaseFile.SaveAtomic(
                        conflictPath,
                        SingleEntryDatabase("conflictcopyentryid", "Conflict copy note", "Work"),
                        string.Empty);

                    store.Reload();

                    Assert(store.GetEntries().Any(entry => entry.Text == "Conflict copy note"),
                        "A channel's cloud conflict copy was not merged into the channel.");
                    Assert(store.GetEntries().Any(entry => entry.Text == "Work note"),
                        "Merging a conflict copy lost the channel's own entry.");
                    Assert(!File.Exists(conflictPath), "A merged channel conflict copy was not removed.");
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void ChannelFilesAreNeverConsumedAsConflictCopies()
        {
            var directory = NewRegressionDirectory();
            try
            {
                var databasePath = Path.Combine(directory, "clipman-history.clipdb");
                var workPath = Path.Combine(directory, "clipman-channel-work.clipdb");
                var workPcPath = Path.Combine(directory, "clipman-channel-work-pc.clipdb");

                var doc = new SyncRulesDocument { Enabled = true };
                doc.Channels.Add(new SyncChannel { Name = "Work", Route = new SyncRoute { Groups = new List<string> { "Work" } } });
                doc.Channels.Add(new SyncChannel { Name = "Work-PC", Route = new SyncRoute { Groups = new List<string> { "WorkPc" } } });
                doc.Devices.Add(new SyncDevice { Name = "Desktop", Channels = new List<string> { "*" } });

                using (var store = new ClipStore(databasePath, string.Empty, "Desktop"))
                {
                    Assert(store.SetSyncRules(doc) == null, "Enabling two similarly named channels should succeed.");

                    ClipDatabaseFile.SaveAtomic(workPath, SingleEntryDatabase("workentryid", "Work channel note", "Work"), string.Empty);
                    ClipDatabaseFile.SaveAtomic(workPcPath, SingleEntryDatabase("workpcentryid", "Work PC channel note", "WorkPc"), string.Empty);

                    store.Reload();

                    Assert(File.Exists(workPath) && File.Exists(workPcPath),
                        "A declared channel file was consumed as another channel's conflict copy.");
                    var view = store.GetEntries();
                    Assert(view.Any(entry => entry.Text == "Work channel note"), "The work channel was lost.");
                    Assert(view.Any(entry => entry.Text == "Work PC channel note"), "The work-pc channel was lost.");
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void RemovingAChannelRelocatesItsEntries()
        {
            var directory = NewRegressionDirectory();
            try
            {
                var databasePath = Path.Combine(directory, "clipman-history.clipdb");
                var channelPath = Path.Combine(directory, "clipman-channel-work.clipdb");
                using (var store = new ClipStore(databasePath, string.Empty, "Desktop"))
                {
                    Assert(store.SetSyncRules(WorkChannelRules("Desktop")) == null, "Enabling sync rules should succeed.");
                    var entry = store.AddText("Work note", "MoveToTop", 100, 0, "Work");
                    Assert(entry != null, "The channel fixture entry was not created.");
                    Assert(ClipDatabaseFile.Load(channelPath, string.Empty).Entries.Any(item => item.Id == entry.Id),
                        "The fixture entry did not start in the work channel.");

                    var withoutWork = new SyncRulesDocument { Enabled = true };
                    withoutWork.Devices.Add(new SyncDevice { Name = "Desktop", Channels = new List<string> { "*" } });
                    Assert(store.SetSyncRules(withoutWork) == null, "Removing a channel should succeed.");

                    Assert(store.GetSyncChannelKeys().Count == 0, "The removed channel is still in the rules document.");
                    Assert(ClipDatabaseFile.Load(databasePath, string.Empty).Entries.Any(item => item.Id == entry.Id),
                        "Removing a channel did not relocate its entry back into the history file.");
                    Assert(!ClipDatabaseFile.Load(channelPath, string.Empty).Entries.Any(item => item.Id == entry.Id),
                        "The removed channel's file kept the entry it should have handed back.");
                    Assert(store.GetEntries().Count(item => item.Id == entry.Id) == 1,
                        "The view lost or duplicated an entry whose channel was removed.");

                    store.Reload();
                    Assert(store.GetEntries().Count(item => item.Id == entry.Id) == 1,
                        "Reloading after a channel removal lost or duplicated the entry.");
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void RemovingAChannelThisDeviceCannotSeeIsRefused()
        {
            var directory = NewRegressionDirectory();
            try
            {
                var databasePath = Path.Combine(directory, "clipman-history.clipdb");
                var doc = new SyncRulesDocument { Enabled = true };
                doc.Channels.Add(new SyncChannel { Name = "Work", Route = new SyncRoute { Groups = new List<string> { "Work" } } });
                doc.Channels.Add(new SyncChannel { Name = "Images", Route = new SyncRoute { Kind = "RichTextImages" } });
                doc.Devices.Add(new SyncDevice { Name = "Limited-PC", Channels = new List<string> { "work" } });

                using (var store = new ClipStore(databasePath, string.Empty, "Limited-PC"))
                {
                    Assert(store.SetSyncRules(doc) == null, "Enabling a restricted subscription should succeed.");

                    var withoutImages = new SyncRulesDocument { Enabled = true };
                    withoutImages.Channels.Add(new SyncChannel { Name = "Work", Route = new SyncRoute { Groups = new List<string> { "Work" } } });
                    withoutImages.Devices.Add(new SyncDevice { Name = "Limited-PC", Channels = new List<string> { "work" } });

                    var error = store.SetSyncRules(withoutImages);
                    Assert(error != null, "Removing a channel this device cannot see should be refused.");
                    Assert(error.IndexOf("Images", StringComparison.Ordinal) >= 0,
                        "The refusal message should name the channel this device cannot see: " + error);
                    Assert(error.IndexOf("not subscribed", StringComparison.Ordinal) >= 0,
                        "The refusal message should explain the device is not subscribed: " + error);

                    Assert(store.GetSyncChannelKeys().Count == 2, "The refused edit must not change the rules document.");
                    var unchanged = store.GetSyncRules();
                    Assert(unchanged.Channels.Any(channel => channel.Name == "Images"),
                        "The refused edit removed the channel from the stored document.");
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void FoldedStorageNameCollisionLoadsButCannotBeSaved()
        {
            var directory = NewRegressionDirectory();
            try
            {
                var databasePath = Path.Combine(directory, "clipman-history.clipdb");
                var rulesPath = Path.Combine(directory, "clipman-sync-rules.clipdb");

                var doc = new SyncRulesDocument { Enabled = true };
                doc.Channels.Add(new SyncChannel { Name = "My Work", Route = new SyncRoute { Groups = new List<string> { "Work" } } });
                doc.Channels.Add(new SyncChannel { Name = "My-Work", Route = new SyncRoute { Groups = new List<string> { "Personal" } } });
                doc.Devices.Add(new SyncDevice { Name = "Desktop", Channels = new List<string> { "*" } });
                ClipDatabaseFile.SaveAtomic(rulesPath, doc, string.Empty);

                Assert(SyncRuleEngine.Validate(doc) != null,
                    "Validate must still reject a folded-storage-name collision on edit.");
                Assert(SyncRuleEngine.IsUsable(doc),
                    "IsUsable must tolerate a folded-storage-name collision already saved to disk.");

                using (var store = new ClipStore(databasePath, string.Empty, "Desktop"))
                {
                    Assert(store.GetSyncChannelKeys().Count == 2,
                        "A previously-saved colliding document should still load with both channels active.");

                    var error = store.SetSyncRules(SyncRuleEngine.Copy(doc));
                    Assert(error != null,
                        "SetSyncRules should refuse to save a new document with a folded-storage-name collision.");
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void SyncRuleSummaryTextIsStable()
        {
            var groups = new SyncRoute { Groups = new List<string> { "Work", "Standup" } };
            Assert(SyncRuleEngine.RouteSummary(groups) == "Groups: Work, Standup",
                "Groups routes should summarize as \"Groups: ...\".");

            var images = new SyncRoute { Kind = "RichTextImages" };
            Assert(SyncRuleEngine.RouteSummary(images) == "Images",
                "Rich-text-image routes should summarize as \"Images\".");

            var devices = new SyncRoute { SourceDevices = new List<string> { "Desktop" } };
            Assert(SyncRuleEngine.RouteSummary(devices) == "From: Desktop",
                "Source-device routes should summarize as \"From: ...\".");

            Assert(SyncRuleEngine.SubscriptionSummary(new List<string> { "*" }) == "All channels",
                "A wildcard subscription should summarize as \"All channels\".");
            Assert(SyncRuleEngine.SubscriptionSummary(new List<string> { "work", "images" }) == "work, images",
                "An explicit channel subscription should summarize as a joined list.");
        }

        private static void ServerPollSchedulingIsBounded()
        {
            Assert(ClipStore.CalculateServerPollDelayMilliseconds(1000, 0) == 2000,
                "Healthy server polling should retain the normal two-second interval.");
            Assert(ClipStore.CalculateServerPollDelayMilliseconds(1000, 2500) == 2000,
                "A near-term retry should not create a tight polling loop.");
            Assert(ClipStore.CalculateServerPollDelayMilliseconds(1000, 7000) == 6000,
                "A failed server poll should sleep until its retry backoff expires.");
        }

        private static void TransientServerPollFailuresAreQuiet()
        {
            Assert(ClipStore.IsTransientServerFailure(new WebException("The operation has timed out", WebExceptionStatus.Timeout)),
                "A server poll timeout should be treated as a transient network failure.");
            Assert(ClipStore.IsTransientServerFailure(new WebException("The request was aborted: The operation has timed out.", WebExceptionStatus.RequestCanceled)),
                "An aborted server poll should be treated as a transient network failure.");
            Assert(ClipStore.IsTransientServerFailure(new WebException("Unable to connect", WebExceptionStatus.ConnectFailure)),
                "A failed server connection should be treated as a transient network failure.");
            Assert(!ClipStore.IsTransientServerFailure(new WebException("Forbidden", WebExceptionStatus.ProtocolError)),
                "A server error response should still be reported straight away.");
            Assert(!ClipStore.IsTransientServerFailure(new InvalidOperationException("Cannot convert payload")),
                "A data error should still be reported straight away.");
            Assert(!ClipStore.IsTransientServerFailure(new WebException("Invalid certificate", WebExceptionStatus.TrustFailure)),
                "A certificate failure must not be hidden by the network grace period.");
            Assert(!ClipStore.IsTransientServerFailure(new WebException("TLS failure", WebExceptionStatus.SecureChannelFailure)),
                "A TLS handshake failure must not be hidden by the network grace period.");
            Assert(ClipStore.IsTransientServerFailure(new TimeoutException()), "A raw timeout should be transient.");
            Assert(ClipStore.IsTransientServerFailure(new System.Net.Sockets.SocketException()), "A socket error should be transient.");
            Assert(ClipStore.IsTransientServerFailure(new IOException("Socket failure", new System.Net.Sockets.SocketException())),
                "A wrapped socket error should be transient.");

            Assert(!ClipStore.ShouldReportTransientServerFailure(0, 5000),
                "No transient failure should mean nothing to report.");
            Assert(!ClipStore.ShouldReportTransientServerFailure(10000, 14000),
                "A timeout that recovers within seconds should not report storage as unavailable.");
            Assert(ClipStore.ShouldReportTransientServerFailure(10000, 10000 + ClipStore.TransientServerFailureGraceMilliseconds),
                "Transient failures that last through the grace period should report storage as unavailable.");
        }

        private static void HistoryStatusRespectsTransientServerGrace()
        {
            var directory = Path.Combine(Path.GetTempPath(), "ClipmanPollStatus-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                using (var store = new ClipStore(Path.Combine(directory, "history.clipdb")))
                {
                    var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                    typeof(ClipStore).GetField("serverClient", flags).SetValue(store,
                        new ServerStorageClient("http://127.0.0.1:1/", "test-token", "test-password", string.Empty, string.Empty));
                    typeof(ClipStore).GetMethod("MarkServerSuccessLocked", flags).Invoke(store, new object[] { false });
                    var context = (ClipmanApplicationContext)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(ClipmanApplicationContext));
                    typeof(ClipmanApplicationContext).GetField("settings", flags).SetValue(context, new AppSettings { StorageMode = "Server", Active = true });
                    typeof(ClipmanApplicationContext).GetField("store", flags).SetValue(context, store);
                    var status = typeof(ClipmanApplicationContext).GetMethod("HistorySteadyStatusText", flags);
                    var report = typeof(ClipStore).GetMethod("ReportServerPollFailureLocked", flags);
                    var raise = typeof(ClipStore).GetMethod("RaiseStorageStateChangedIfPending", flags);
                    var transitions = new List<bool>();
                    store.StorageStateChanged += delegate(object sender, StorageStateChangedEventArgs args) { transitions.Add(args.Unavailable); };
                    report.Invoke(store, new object[] { new WebException("Timeout", WebExceptionStatus.Timeout), "Timeout" });
                    raise.Invoke(store, null);
                    Assert(transitions.Count == 0 && string.IsNullOrEmpty(store.LastStorageError), "A brief timeout announced an outage.");
                    Assert((string)status.Invoke(context, null) == "Ready. Server sync connected.", "The history status bypassed the transient grace period.");
                    typeof(ClipStore).GetField("serverFirstTransientFailureUnixMs", flags).SetValue(store,
                        TimeUtil.NowUnixMs() - ClipStore.TransientServerFailureGraceMilliseconds);
                    report.Invoke(store, new object[] { new WebException("Timeout", WebExceptionStatus.Timeout), "Timeout" });
                    raise.Invoke(store, null);
                    Assert(transitions.SequenceEqual(new[] { true }), "A sustained outage was not announced once.");
                    Assert(((string)status.Invoke(context, null)).Contains("Server unavailable"), "A sustained outage was hidden from history status.");
                    typeof(ClipStore).GetMethod("SetStorageStateLocked", flags).Invoke(store, new object[] { false, string.Empty });
                    typeof(ClipStore).GetMethod("MarkServerSuccessLocked", flags).Invoke(store, new object[] { false });
                    raise.Invoke(store, null);
                    Assert(transitions.SequenceEqual(new[] { true, false }), "Recovery did not announce one transition.");
                    Assert((long)typeof(ClipStore).GetField("serverFirstTransientFailureUnixMs", flags).GetValue(store) == 0, "Recovery retained the grace timestamp.");
                    report.Invoke(store, new object[] { new WebException("Forbidden", WebExceptionStatus.ProtocolError), "Forbidden" });
                    raise.Invoke(store, null);
                    Assert(transitions.SequenceEqual(new[] { true, false, true }), "Protocol errors were incorrectly deferred.");
                }
            }
            finally { Directory.Delete(directory, true); }
        }

        private static void MetadataSuccessCannotMaskFailedDownloads()
        {
            var directory = Path.Combine(Path.GetTempPath(), "ClipmanPollDownload-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var seedPath = Path.Combine(directory, "seed.clipdb");
                ClipDatabaseFile.SaveAtomic(seedPath, new ClipDatabase(), "test-password");
                using (var server = new RecoveringStorageServer(File.ReadAllBytes(seedPath)))
                using (var store = new ClipStore(Path.Combine(directory, "history.clipdb"), "test-password"))
                {
                    var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                    typeof(ClipStore).GetField("serverClient", flags).SetValue(store,
                        new ServerStorageClient(server.Url, "test-token", "test-password", string.Empty, string.Empty));
                    typeof(ClipStore).GetField("syncRulesNextCheckUnixMs", flags).SetValue(store, TimeUtil.NowUnixMs() + 60000);
                    var firstFailure = TimeUtil.NowUnixMs() - ClipStore.TransientServerFailureGraceMilliseconds;
                    typeof(ClipStore).GetField("serverFirstTransientFailureUnixMs", flags).SetValue(store, firstFailure);
                    var poll = typeof(ClipStore).GetMethod("PollServer", flags);
                    server.StallDownloads = true;
                    poll.Invoke(store, new object[] { 0 });
                    Assert(!string.IsNullOrEmpty(store.LastStorageError), "Successful metadata reset an overdue download outage.");
                    Assert((long)typeof(ClipStore).GetField("serverFirstTransientFailureUnixMs", flags).GetValue(store) == firstFailure,
                        "A metadata-only success restarted the grace period.");
                    server.ResumeDownloads();
                    typeof(ClipStore).GetField("serverNextPollUnixMs", flags).SetValue(store, 0L);
                    poll.Invoke(store, new object[] { 0 });
                    Assert(string.IsNullOrEmpty(store.LastStorageError) && store.GetServerSyncStatus().ConsecutiveFailures == 0,
                        "A complete successful download did not recover storage.");
                }
            }
            finally { Directory.Delete(directory, true); }
        }

        private static void UrlLabelsAcceptWindowsPathCharacters()
        {
            var encodedCharacters = new[] { "%22", "%3C", "%3E", "%7C" };
            foreach (var encodedCharacter in encodedCharacters)
            {
                var uri = new Uri("https://example.org/report" + encodedCharacter + "draft.html", UriKind.Absolute);
                var label = LinkPresentation.OfflineLabel(uri);
                Assert(label.Length > 0, "An encoded URL path character prevented an offline label from being generated.");
                Assert(label.IndexOf(".html", StringComparison.OrdinalIgnoreCase) < 0,
                    "A known document extension remained in an offline URL label.");
            }
        }

        private static void RuntimeLogsRotateWithBoundedGenerations()
        {
            var directory = Path.Combine(Path.GetTempPath(), "ClipmanLogRotation-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var path = Path.Combine(directory, "Runtime.log");
                File.WriteAllText(path, "current");
                File.WriteAllText(Path.Combine(directory, "Runtime.1.log"), "first");
                File.WriteAllText(Path.Combine(directory, "Runtime.2.log"), "second");
                File.WriteAllText(Path.Combine(directory, "Runtime.3.log"), "oldest");

                Program.RotateLogFiles(path, 1, 3);

                Assert(!File.Exists(path), "The full active log was not rotated.");
                Assert(File.ReadAllText(Path.Combine(directory, "Runtime.1.log")) == "current",
                    "The active log did not become the newest retained generation.");
                Assert(File.ReadAllText(Path.Combine(directory, "Runtime.2.log")) == "first",
                    "The first retained log generation was not advanced.");
                Assert(File.ReadAllText(Path.Combine(directory, "Runtime.3.log")) == "second",
                    "The oldest retained generation was not bounded correctly.");
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void EmbeddedImagePropertiesPreserveImageContent()
        {
            var directory = Path.Combine(Path.GetTempPath(), "ClipmanWindowsRegression-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                byte[] png;
                using (var image = new Bitmap(2, 3))
                using (var stream = new MemoryStream())
                {
                    image.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
                    png = stream.ToArray();
                }
                var originalText = RichImageData.FallbackText("Clipboard image.png", png);
                var payload = new RichTextPayload
                {
                    Version = 1,
                    HtmlFragment = RichImageData.BuildHtml(png, "image/png", "Clipboard image.png", "Image: Clipboard image.png"),
                    PreferredFormat = "Html"
                };
                var databasePath = Path.Combine(directory, "history.clipdb");
                var database = new ClipDatabase();
                database.Entries.Add(new ClipEntry
                {
                    Id = "image-entry",
                    Text = originalText,
                    RichText = payload,
                    RichTextUpdatedUnixMs = 123
                });
                ClipDatabaseFile.SaveAtomic(databasePath, database, string.Empty);

                using (var form = new EntryPropertiesForm(database.Entries[0], false, string.Empty, string.Empty, false))
                {
                    var content = form.Controls.OfType<TextBox>().First(control => control.AccessibleName == "Image content");
                    Assert(content.ReadOnly, "The image identity field remained editable.");
                    Assert(string.IsNullOrEmpty(content.AccessibleDescription) &&
                        ContextHelp.Description(content).IndexOf("cannot be edited", StringComparison.OrdinalIgnoreCase) >= 0,
                        "The image editor must retain its read-only explanation under F1 without repeating it on focus.");
                }

                using (var store = new ClipStore(databasePath, string.Empty))
                {
                    store.SetNameAndText("image-entry", "Renamed image", originalText + " altered");
                    store.SetTemplate("image-entry", true);
                    var updated = store.GetEntries().Single(entry => entry.Id == "image-entry");
                    Assert(updated.Name == "Renamed image", "Renaming an image entry was blocked.");
                    Assert(updated.Text == originalText, "Editing image properties changed its stable identity text.");
                    Assert(updated.RichText != null && updated.RichText.HtmlFragment == payload.HtmlFragment,
                        "Editing image properties discarded its embedded image payload.");
                    Assert(!updated.IsTemplate, "An image entry was converted into a template.");
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void EqualSyncRulesRetainDownloadedRevision()
        {
            var cached = new SyncRulesDocument { UpdatedUnixMs = 1000, UpdatedBy = "Desktop" };
            var downloaded = new SyncRulesDocument { UpdatedUnixMs = 1000, UpdatedBy = "Desktop" };
            var merged = SyncRuleEngine.MergeDocuments(cached, downloaded);

            Assert(ReferenceEquals(merged, cached),
                "The fixture must reproduce the equal-document merge choosing the cached instance.");
            Assert(ClipStore.RevisionForMergedRules(merged, downloaded, "server-revision") == "server-revision",
                "Semantically identical rules should retain the downloaded revision and avoid another GET on the next poll.");

            downloaded.UpdatedUnixMs = 999;
            Assert(ClipStore.RevisionForMergedRules(merged, downloaded, "stale-revision") == string.Empty,
                "A locally newer rules document must not claim the downloaded revision.");
        }

        private static void UpdaterSelectsWindowsPackageFromMixedReleaseAssets()
        {
            var serviceType = typeof(UpdateService);
            var releaseType = serviceType.GetNestedType("GitHubReleaseInfo", BindingFlags.NonPublic);
            var assetType = serviceType.GetNestedType("GitHubReleaseAsset", BindingFlags.NonPublic);
            var selector = serviceType.GetMethod("FindPortableZipAsset", BindingFlags.Static | BindingFlags.NonPublic);
            Assert(releaseType != null && assetType != null && selector != null,
                "The updater release model or package selector could not be located.");

            var release = Activator.CreateInstance(releaseType);
            releaseType.GetProperty("TagName").SetValue(release, "v3.1.15", null);
            var assets = (System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(assetType));
            foreach (var name in new[]
            {
                "Clipman-3.1.15-Source.zip",
                "Clipman-3.1.15.zip", "Clipman-Windows-x64-3.1.15.zip", "Clipman-Windows-x64-3.1.15.zip.sig",
                "Clipman-macOS-3.1.15.zip"
            })
            {
                var asset = Activator.CreateInstance(assetType);
                assetType.GetProperty("Name").SetValue(asset, name, null);
                assetType.GetProperty("BrowserDownloadUrl").SetValue(asset, "https://github.com/OnjLouis/Clipman/releases/download/" + releaseType.GetProperty("TagName").GetValue(release, null) + "/" + name, null);
                assets.Add(asset);
            }
            releaseType.GetProperty("Assets").SetValue(release, assets, null);

            var selected = selector.Invoke(null, new[] { release });
            var selectedName = selected == null ? string.Empty : (string)assetType.GetProperty("Name").GetValue(selected, null);
            Assert(selectedName == "Clipman-Windows-x64-3.1.15.zip",
                "The updater selected '" + selectedName + "' instead of the Windows program ZIP.");
        }

        private static void UpdaterSkipsReleasesWithoutWindowsPackage()
        {
            var serviceType = typeof(UpdateService);
            var releaseType = serviceType.GetNestedType("GitHubReleaseInfo", BindingFlags.NonPublic);
            var assetType = serviceType.GetNestedType("GitHubReleaseAsset", BindingFlags.NonPublic);
            var selector = serviceType.GetMethod("LatestWindowsRelease", BindingFlags.Static | BindingFlags.NonPublic);
            Assert(releaseType != null && assetType != null && selector != null,
                "The compatible Windows release selector could not be located.");

            var releases = (System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(releaseType));
            foreach (var fixture in new[]
            {
                new { Tag = "v3.1.17", Assets = new[] { "Clipman-Windows-x64-3.1.17.zip" } },
                new { Tag = "v3.1.16", Assets = new[] { "Clipman-3.1.16.zip", "Clipman-Android-3.1.16.apk" } },
                new { Tag = "v3.1.15", Assets = new[] { "Clipman-Windows-x64-3.1.15.zip", "Clipman-Windows-x64-3.1.15.zip.sig" } }
            })
            {
                var release = Activator.CreateInstance(releaseType);
                releaseType.GetProperty("TagName").SetValue(release, fixture.Tag, null);
                var assets = (System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(assetType));
                foreach (var name in fixture.Assets)
                {
                    var asset = Activator.CreateInstance(assetType);
                    assetType.GetProperty("Name").SetValue(asset, name, null);
                    assetType.GetProperty("BrowserDownloadUrl").SetValue(asset, "https://github.com/OnjLouis/Clipman/releases/download/" + releaseType.GetProperty("TagName").GetValue(release, null) + "/" + name, null);
                    assets.Add(asset);
                }
                releaseType.GetProperty("Assets").SetValue(release, assets, null);
                releases.Add(release);
            }

            var selected = selector.Invoke(null, new object[] { releases });
            var selectedTag = selected == null ? string.Empty : (string)releaseType.GetProperty("TagName").GetValue(selected, null);
            Assert(selectedTag == "v3.1.15",
                "The updater selected '" + selectedTag + "' instead of the newest release with a Windows package.");
        }

        private static void WindowsUpdateSignaturesBindPackageAndVersion()
        {
            var package = Encoding.ASCII.GetBytes("exact package bytes");
            var version = new Version(3, 1, 15);
            var url = "https://github.com/OnjLouis/Clipman/releases/download/v3.1.15/Clipman-Windows-x64-3.1.15.zip";
            Assert(WindowsUpdateSignature.DownloadVersion(url) == version, "A current Windows release must resolve to its exact version.");
            foreach (var badUrl in new[]
            {
                url.Replace("https:", "http:"), url.Replace("github.com", "example.invalid"),
                url.Replace("x64", "arm64"), url.Replace("v3.1.15", "v3.1.16"), url + "?download"
            })
            {
                Assert(WindowsUpdateSignature.DownloadVersion(badUrl) == null, "An unexpected update URL was accepted.");
            }
            using (var rsa = new RSACryptoServiceProvider(3072, new CspParameters(24) { Flags = CspProviderFlags.CreateEphemeralKey }))
            using (var hash = SHA256.Create())
            {
                var algorithm = CryptoConfig.MapNameToOID("SHA256");
                var digest = BitConverter.ToString(hash.ComputeHash(package)).Replace("-", "").ToLowerInvariant();
                var message = Encoding.ASCII.GetBytes("Clipman Windows x64 ZIP\n3.1.15\n" + digest + "\n");
                var signature = rsa.SignData(message, algorithm);
                var publicKey = rsa.ToXmlString(false);
                using (var input = new MemoryStream(package))
                {
                    WindowsUpdateSignature.Verify(input, signature, version, publicKey);
                }
                AssertWindowsUpdateRejected(package, null, version, publicKey);
                AssertWindowsUpdateRejected(package, signature.Take(signature.Length - 1).ToArray(), version, publicKey);
                AssertWindowsUpdateRejected(package, signature.Concat(new byte[] { 0 }).ToArray(), version, publicKey);
                AssertWindowsUpdateRejected(package, new byte[signature.Length], version, publicKey);
                AssertWindowsUpdateRejected(package, signature, new Version(3, 1, 16), publicKey);
                package[0] ^= 1;
                AssertWindowsUpdateRejected(package, signature, version, publicKey);
            }
        }

        private static void AssertWindowsUpdateRejected(byte[] package, byte[] signature, Version version, string publicKey)
        {
            using (var input = new MemoryStream(package))
            {
                try
                {
                    WindowsUpdateSignature.Verify(input, signature, version, publicKey);
                }
                catch (InvalidDataException)
                {
                    return;
                }
                throw new InvalidOperationException("An invalid Windows update signature was accepted.");
            }
        }

        private static void WindowsUpdateRestoresPreviousFiles()
        {
            var root = Path.Combine(Path.GetTempPath(), "ClipmanUpdateTest-" + Guid.NewGuid().ToString("N"));
            var target = Path.Combine(root, "install");
            var stage = Path.Combine(root, "stage");
            try
            {
                Directory.CreateDirectory(Path.Combine(target, "Settings"));
                Directory.CreateDirectory(Path.Combine(stage, "sounds"));
                var original = Path.Combine(target, "clipman.exe");
                File.Copy(typeof(Program).Assembly.Location, original);
                File.Copy(original, Path.Combine(stage, "clipman.exe"));
                File.WriteAllText(Path.Combine(target, "Manual.html"), "old manual");
                File.WriteAllText(Path.Combine(target, "Settings", "sentinel"), "existing settings and history");
                File.WriteAllText(Path.Combine(stage, "Manual.html"), "new manual");
                File.WriteAllText(Path.Combine(stage, "LICENSE.txt"), "new license");
                File.WriteAllText(Path.Combine(stage, "sqlite3.dll"), "new library");
                File.WriteAllText(Path.Combine(stage, "sounds", "copy.wav"), "new sound");
                var version = typeof(Program).Assembly.GetName().Version;
                var current = new Version(version.Major, version.Minor, version.Build);
                bool rejected = false;
                using (File.Open(original, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    try { Program.InstallWindowsUpdate(stage, target, current); }
                    catch (IOException) { rejected = true; }
                }
                Assert(rejected, "The open executable should prevent installation.");
                Assert(File.ReadAllText(Path.Combine(target, "Manual.html")) == "old manual", "The existing manual was not restored.");
                Assert(!File.Exists(Path.Combine(target, "LICENSE.txt")) && !Directory.Exists(Path.Combine(target, "sounds")), "Rollback left staged files behind.");
                Assert(!Directory.GetFileSystemEntries(target, ".clipman-update*").Any(), "Rollback left a temporary file behind.");
                Program.InstallWindowsUpdate(stage, target, current);
                Assert(File.ReadAllText(Path.Combine(target, "Manual.html")) == "new manual", "The verified update did not replace the manual.");
                Assert(File.ReadAllText(Path.Combine(target, "Settings", "sentinel")) == "existing settings and history", "The update changed live data.");
                Assert(!Directory.GetFileSystemEntries(target, ".clipman-update*").Any(), "Successful replacement left a temporary file behind.");
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        private static void SingleModifierHotkeyWarningPreferenceDefaultsAndRoundTrips()
        {
            Assert(new AppSettings().ConfirmSingleModifierHotkeys,
                "New settings must warn before saving a single-modifier global hotkey.");
            Assert(JsonUtil.Deserialize<AppSettings>("{}").ConfirmSingleModifierHotkeys,
                "Settings created before the preference existed must retain the warning by default.");

            var settings = new AppSettings { ConfirmSingleModifierHotkeys = false };
            var restored = JsonUtil.Deserialize<AppSettings>(JsonUtil.SerializePretty(settings));
            Assert(!restored.ConfirmSingleModifierHotkeys,
                "Suppressing the single-modifier warning did not survive settings serialization.");
        }

        private static void QuickClipSettingsAndManualEntriesRoundTrip()
        {
            Assert(string.IsNullOrEmpty(new AppSettings().QuickClipHotkey),
                "Quick Clip's global hotkey must be unset by default.");
            var settings = new AppSettings { QuickClipHotkey = "Ctrl+Shift+N" };
            var restored = JsonUtil.Deserialize<AppSettings>(JsonUtil.SerializePretty(settings));
            Assert(restored.QuickClipHotkey == "Ctrl+Shift+N",
                "The Quick Clip global hotkey did not survive settings serialization.");

            var directory = Path.Combine(Path.GetTempPath(), "ClipmanWindowsRegression-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                using (var store = new ClipStore(Path.Combine(directory, "history.clipdb"), string.Empty, "Quick Clip device"))
                {
                    store.AddManualEntry("Earlier", string.Empty, "GitHub", false, false, "MoveToTop", 100, 0);
                    var saved = store.AddManualEntry("Quick note", "Release note", "github", true, true, "MoveToTop", 100, 0);
                    var entries = store.GetEntries();
                    Assert(saved != null && saved.Text == "Quick note" && saved.Name == "Release note",
                        "Quick Clip did not preserve its text and optional name.");
                    Assert(saved.Group == "GitHub" && saved.SourceMachine == "Quick Clip device",
                        "Quick Clip did not canonicalize its group or retain the configured device name.");
                    Assert(saved.Pinned && saved.IsTemplate && entries.Count == 2,
                        "Quick Clip did not preserve its entry options or created an unexpected duplicate.");
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void EntryEditorsReserveEnterForMultilineText()
        {
            var existing = new ClipEntry { Text = "First line" };
            using (var properties = new EntryPropertiesForm(existing, false, string.Empty, QuickPasteModes.PasteRestore, false))
            using (var quickClip = new EntryPropertiesForm(null, false, string.Empty, QuickPasteModes.PasteRestore, false, true))
            {
                AssertEntryEditorUsesExplicitSave(properties, "Entry Properties");
                AssertEntryEditorUsesExplicitSave(quickClip, "Quick Clip");
            }
        }

        private static void StartupCapturePreservesExistingClipOwnership()
        {
            Assert(ClipmanApplicationContext.DuplicateModeForCapture(true, "MoveToTop") == "Ignore",
                "Startup capture must not retouch an existing clip.");
            Assert(ClipmanApplicationContext.DuplicateModeForCapture(false, "MoveToTop") == "MoveToTop",
                "Ordinary clipboard capture must retain the configured duplicate behavior.");
        }

        private static void FilteredPinnedLinksMoveWithinVisibleSection()
        {
            var directory = Path.Combine(Path.GetTempPath(), "ClipmanWindowsRegression-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                using (var store = new ClipStore(Path.Combine(directory, "history.clipdb"), string.Empty, "Test device"))
                {
                    var firstLink = store.AddManualEntry("https://example.com/first", string.Empty, string.Empty, true, false, "Keep", 100, 0);
                    store.AddManualEntry("Hidden pinned text", string.Empty, string.Empty, true, false, "Keep", 100, 0);
                    var secondLink = store.AddManualEntry("https://example.com/second", string.Empty, string.Empty, true, false, "Keep", 100, 0);

                    store.MoveEntries(
                        new[] { secondLink.Id },
                        -1,
                        new[] { firstLink.Id, secondLink.Id });

                    var visibleLinks = store.GetEntries("Manual", "All", false)
                        .Where(entry => entry.Pinned && LinkClassifier.IsLinkOnlyText(entry.Text))
                        .Select(entry => entry.Id)
                        .ToList();
                    Assert(visibleLinks.SequenceEqual(new[] { secondLink.Id, firstLink.Id }),
                        "Moving a pinned link acted on a hidden Text entry instead of the adjacent visible link.");
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void AssertEntryEditorUsesExplicitSave(EntryPropertiesForm form, string description)
        {
            var editor = form.Controls.OfType<TextBox>().Single(control => control.AccessibleName == "Clipboard text");
            var save = form.Controls.OfType<Button>().Single(control => control.DialogResult == DialogResult.OK);
            Assert(editor.Multiline && editor.AcceptsReturn,
                description + " must insert a new line when Enter is pressed in Clipboard text.");
            Assert(save.Text == "&Save" && ReferenceEquals(form.AcceptButton, save),
                description + " must expose an explicit Alt+S Save action.");
            Assert(EntryPropertiesForm.IsSaveShortcut(Keys.Control | Keys.Enter),
                description + " must save with Ctrl+Enter.");
            Assert(!EntryPropertiesForm.IsSaveShortcut(Keys.Enter) &&
                   !EntryPropertiesForm.IsSaveShortcut(Keys.Control | Keys.Shift | Keys.Enter),
                description + " must reserve plain Enter for multiline text and require the exact save shortcut.");
        }

        private static void NewerEntriesSurviveStaleRelocationMarkers()
        {
            var movedAt = TimeUtil.NowUnixMs() - 1000;
            var target = new ClipDatabase();
            target.DeletedEntries.Add(new DeletedClipEntry
            {
                Id = "movedid",
                TextHash = string.Empty,
                DeletedUnixMs = movedAt,
                SourceMachine = "Other"
            });
            var source = SingleEntryDatabase("movedid", "Restored", "Work");
            source.Entries[0].CreatedUnixMs = movedAt + 1;
            source.Entries[0].LastUsedUnixMs = movedAt + 1;
            source.Entries[0].ModifiedUnixMs = movedAt + 1;

            SyncConflictResolver.MergeInto(target, source);

            Assert(target.Entries.Any(entry => entry.Id == "movedid"),
                "A stale relocation marker deleted a newer entry with the same identity.");
            Assert(!target.DeletedEntries.Any(marker => marker.Id == "movedid"),
                "A superseded relocation marker remained after the newer entry won.");
        }

        private static void DuplicateTextConvergesOnStableIdentity()
        {
            var first = SingleEntryDatabase("b-id", "Same text", string.Empty);
            var second = SingleEntryDatabase("a-id", "Same text", string.Empty);
            first.Entries[0].CreatedUnixMs = second.Entries[0].CreatedUnixMs = 100;
            first.Entries[0].LastUsedUnixMs = second.Entries[0].LastUsedUnixMs = 200;
            first.Entries[0].ModifiedUnixMs = second.Entries[0].ModifiedUnixMs = 300;

            var leftFirst = SingleEntryDatabase("b-id", "Same text", string.Empty);
            leftFirst.Entries[0].CreatedUnixMs = 100;
            leftFirst.Entries[0].LastUsedUnixMs = 200;
            leftFirst.Entries[0].ModifiedUnixMs = 300;
            SyncConflictResolver.MergeInto(leftFirst, second);

            var rightFirst = SingleEntryDatabase("a-id", "Same text", string.Empty);
            rightFirst.Entries[0].CreatedUnixMs = 100;
            rightFirst.Entries[0].LastUsedUnixMs = 200;
            rightFirst.Entries[0].ModifiedUnixMs = 300;
            SyncConflictResolver.MergeInto(rightFirst, first);

            Assert(leftFirst.Entries.Count == 1 && rightFirst.Entries.Count == 1,
                "Merging duplicate text retained more than one entry.");
            Assert(leftFirst.Entries[0].Id == "a-id" && rightFirst.Entries[0].Id == "a-id",
                "Duplicate text selected different identities for opposite merge directions.");
        }

        private static void UnchangedServerDownloadsDoNotRewriteChannelCaches()
        {
            Assert(!ClipStore.DownloadedCacheNeedsWrite("same", "same", true),
                "An unchanged downloaded channel should preserve its existing cache file.");
            Assert(ClipStore.DownloadedCacheNeedsWrite("old", "new", true),
                "Changed downloaded channel content must replace its cache file.");
            Assert(ClipStore.DownloadedCacheNeedsWrite("same", "same", false),
                "A missing downloaded channel cache must be created.");
        }

        private static void NewChannelEntriesStayAtEndOfManualOrder()
        {
            var directory = NewRegressionDirectory();
            try
            {
                var databasePath = Path.Combine(directory, "clipman-history.clipdb");
                var channelPath = Path.Combine(directory, "clipman-channel-work.clipdb");
                ClipDatabaseFile.SaveAtomic(Path.Combine(directory, "clipman-sync-rules.clipdb"), WorkChannelRules("Desktop"), string.Empty);

                var core = new ClipDatabase();
                core.Entries.Add(new ClipEntry { Id = "core-first", Text = "Core first", CreatedUnixMs = 1000, LastUsedUnixMs = 1000, ModifiedUnixMs = 1000, ManualOrder = 1 });
                core.Entries.Add(new ClipEntry { Id = "core-second", Text = "Core second", CreatedUnixMs = 2000, LastUsedUnixMs = 2000, ModifiedUnixMs = 2000, ManualOrder = 2 });
                ClipDatabaseFile.SaveAtomic(databasePath, core, string.Empty);

                var work = new ClipDatabase();
                work.Entries.Add(new ClipEntry { Id = "channel-new", Text = "Channel new", Group = "Work", CreatedUnixMs = 3000, LastUsedUnixMs = 3000, ModifiedUnixMs = 3000, ManualOrder = 1 });
                ClipDatabaseFile.SaveAtomic(channelPath, work, string.Empty);

                using (var store = new ClipStore(databasePath, string.Empty, "Desktop"))
                {
                    var ids = store.GetEntries("Manual", "All", false).Select(entry => entry.Id).ToList();
                    Assert(ids.SequenceEqual(new[] { "core-first", "core-second", "channel-new" }),
                        "A newly created entry in another channel jumped ahead of older manual-order entries.");
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void HistoryWindowConstructsWithoutSelection()
        {
            var directory = Path.Combine(Path.GetTempPath(), "ClipmanWindowsRegression-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                using (var store = new ClipStore(Path.Combine(directory, "history.clipdb")))
                using (var form = CreateTestHistoryForm(store, () => new List<ClipboardEventSummary>()))
                {
                    Assert(form.MainMenuStrip != null, "The history window did not finish constructing its menu.");
                    var helpMenu = form.MainMenuStrip.Items.OfType<ToolStripMenuItem>()
                        .Single(item => item.Text.Replace("&", "") == "Help");
                    var helpMnemonics = new HashSet<char>();
                    foreach (var item in helpMenu.DropDownItems.OfType<ToolStripMenuItem>())
                    {
                        for (var index = 0; index + 1 < item.Text.Length; index++)
                        {
                            if (item.Text[index] != '&') continue;
                            if (item.Text[index + 1] == '&') { index++; continue; }
                            Assert(helpMnemonics.Add(char.ToUpperInvariant(item.Text[index + 1])),
                                "The Help menu has a duplicate mnemonic: " + item.Text);
                            break;
                        }
                    }
                    var textList = (ListView)typeof(HistoryForm)
                        .GetField("list", BindingFlags.Instance | BindingFlags.NonPublic)
                        .GetValue(form);
                    var fileList = (ListView)typeof(HistoryForm)
                        .GetField("fileEventsList", BindingFlags.Instance | BindingFlags.NonPublic)
                        .GetValue(form);
                    Assert(textList.AccessibleName == "Text history",
                        "The text history list did not expose its current section name.");
                    Assert(string.IsNullOrEmpty(textList.AccessibleDescription),
                        "The text history list exposed stale keyboard instructions to screen readers.");
                    Assert(fileList.AccessibleName == "File history",
                        "The file history list did not expose its current section name.");
                    Assert(string.IsNullOrEmpty(fileList.AccessibleDescription),
                        "The file history list exposed verbose keyboard instructions to screen readers.");
                    var filterPanel = (FlowLayoutPanel)typeof(HistoryForm)
                        .GetField("filterPanel", BindingFlags.Instance | BindingFlags.NonPublic)
                        .GetValue(form);
                    var filterLabel = filterPanel.Controls.OfType<Label>().Single();
                    Assert(filterLabel.Text == "Filter (&G):",
                        "The History filter mnemonic did not agree with its Alt+G command.");
                    var statusText = (ToolStripStatusLabel)typeof(HistoryForm)
                        .GetField("statusText", BindingFlags.Instance | BindingFlags.NonPublic)
                        .GetValue(form);
                    Assert(statusText.Text == "0 clipboard entries. Ready. Using local or shared-folder history.",
                        "The history status did not put the active section count before storage state.");
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void HistoryExplanationsAreReservedForHelp()
        {
            var directory = NewRegressionDirectory();
            try
            {
                using (var store = new ClipStore(Path.Combine(directory, "history.clipdb")))
                using (var form = CreateTestHistoryForm(store, () => new List<ClipboardEventSummary>()))
                {
                    var controls = new List<Control>();
                    Action<Control> collect = null;
                    collect = parent =>
                    {
                        foreach (Control child in parent.Controls)
                        {
                            controls.Add(child);
                            collect(child);
                        }
                    };
                    collect(form);
                    var filter = controls.Single(control => control.AccessibleName == "History filter");
                    Assert(string.IsNullOrEmpty(filter.AccessibleDescription),
                        "The history filter still reads its F1 explanation automatically.");
                    Assert(ContextHelp.Description(filter) == "Choose a clipboard group or device to show.",
                        "F1 lost the history filter explanation.");
                    var buttons = controls.OfType<ShortcutButton>().ToList();
                    Assert(buttons.Count == 4, "Expected both Close buttons and both file-history actions.");
                    foreach (var button in buttons)
                    {
                        Assert(string.IsNullOrEmpty(button.AccessibleDescription),
                            button.AccessibleName + " still reads its F1 explanation automatically.");
                        Assert(!string.IsNullOrEmpty(ContextHelp.Description(button)),
                            button.AccessibleName + " lost its F1 help.");
                        Assert(button.AccessibilityObject.KeyboardShortcut == button.ShortcutText,
                            button.AccessibleName + " lost its native shortcut announcement.");
                        if (button.AccessibleName == "Close")
                        {
                            Assert(ContextHelp.Description(button) == "Closes the history window. Shortcut Escape.",
                                "F1 lost the history-specific Close explanation.");
                            Assert(button.ShortcutKeys == Keys.Escape, "Close lost its Escape shortcut.");
                        }
                    }
                }
            }
            finally { Directory.Delete(directory, true); }
        }

        private static void UnchangedHistoryReloadsKeepNativeRowsStable()
        {
            var directory = NewRegressionDirectory();
            try
            {
                using (var store = new ClipStore(Path.Combine(directory, "history.clipdb")))
                {
                    store.AddManualEntry("Stable history row", string.Empty, string.Empty, false, false, string.Empty, 100, 0);
                    var fileEvents = new List<ClipboardEventSummary>
                    {
                        new ClipboardEventSummary
                        {
                            Id = "stable-file-row",
                            CapturedAt = new DateTime(2026, 9, 8, 18, 0, 0),
                            Source = "Explorer",
                            Operation = "Copy",
                            FileCount = 1,
                            Files = new List<string> { @"C:\stable.txt" }
                        }
                    };
                    using (var form = CreateTestHistoryForm(store, () => fileEvents))
                    {
                        var textList = (ListView)typeof(HistoryForm)
                            .GetField("list", BindingFlags.Instance | BindingFlags.NonPublic)
                            .GetValue(form);
                        var fileList = (ListView)typeof(HistoryForm)
                            .GetField("fileEventsList", BindingFlags.Instance | BindingFlags.NonPublic)
                            .GetValue(form);
                        var originalTextRow = textList.Items.Cast<ListViewItem>().Single(item => item.Tag is ClipEntry);
                        var originalFileRow = fileList.Items.Cast<ListViewItem>().Single(item => item.Tag is ClipboardEventSummary);

                        form.Reload();

                        Assert(ReferenceEquals(originalTextRow, textList.Items.Cast<ListViewItem>().Single(item => item.Tag is ClipEntry)),
                            "An unchanged history reload replaced the focused text row control.");
                        Assert(ReferenceEquals(originalFileRow, fileList.Items.Cast<ListViewItem>().Single(item => item.Tag is ClipboardEventSummary)),
                            "An unchanged history reload replaced the focused file row control.");
                    }
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void QueuedCopyTimestampsFlushToTheCorrectHistory()
        {
            var directory = NewRegressionDirectory();
            try
            {
                var originalPath = Path.Combine(directory, "original.clipdb");
                var nextPath = Path.Combine(directory, "next.clipdb");
                var original = new ClipEntry { Id = "same-id", Text = "Original", LastUsedUnixMs = 1 };
                var next = new ClipEntry { Id = "same-id", Text = "Next", LastUsedUnixMs = 1 };
                ClipDatabaseFile.SaveAtomic(originalPath, new ClipDatabase { Entries = new List<ClipEntry> { original } });
                ClipDatabaseFile.SaveAtomic(nextPath, new ClipDatabase { Entries = new List<ClipEntry> { next } });
                using (var store = new ClipStore(originalPath))
                {
                    store.QueueLastUsedSave(new[] { original.Id });
                    store.SetDatabasePath(nextPath);
                    Assert(ClipDatabaseFile.Load(originalPath).Entries.Single().LastUsedUnixMs > 1,
                        "Moving history lost the previous pending copy timestamp.");
                    Assert(store.GetEntryById(next.Id).LastUsedUnixMs == 1,
                        "A pending copy timestamp changed the entry in the new history.");
                    store.QueueLastUsedSave(new[] { next.Id });
                }
                Assert(ClipDatabaseFile.Load(nextPath).Entries.Single().LastUsedUnixMs > 1,
                    "Application shutdown lost a pending copy timestamp.");
            }
            finally { Directory.Delete(directory, true); }
        }

        private static void ConfirmedDeletionReturnsBeforeStorageCanFinish()
        {
            var directory = NewRegressionDirectory();
            try
            {
                var path = Path.Combine(directory, "history.clipdb");
                using (var store = new ClipStore(path))
                {
                    store.AddManualEntry("Delete later", string.Empty, string.Empty, false, false, string.Empty, 100, 0);
                    using (var form = CreateTestHistoryForm(store, () => new List<ClipboardEventSummary>(),
                        new AppSettings { ConfirmDeletions = false }))
                    {
                        const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
                        var list = (ListView)typeof(HistoryForm).GetField("list", instance).GetValue(form);
                        var lockObject = typeof(ClipStore).GetField("sync", instance).GetValue(store);
                        form.Show();
                        list.Items[0].Selected = true;
                        var id = ((ClipEntry)list.Items[0].Tag).Id;
                        lock (lockObject)
                        {
                            typeof(HistoryForm).GetMethod("DeleteSelected", instance).Invoke(form, null);
                            Assert(store.GetEntryById(id) != null && list.Items.Count == 1,
                                "The confirmed deletion finished synchronously while storage was busy.");
                        }
                        Assert(WaitUntil(() => { Application.DoEvents(); return list.Items.Count == 0; }, 5000),
                            "The completed deletion did not refresh the history list.");
                        Assert(ClipDatabaseFile.Load(path).Entries.Count == 0,
                            "The history view showed deletion before it was saved.");
                    }
                }
            }
            finally { Directory.Delete(directory, true); }
        }

        private static void HistoryPushLetsEscapeCloseWhileSaving()
        {
            var directory = NewRegressionDirectory();
            try
            {
                var path = Path.Combine(directory, "history.clipdb");
                using (var store = new ClipStore(path))
                {
                    store.AddManualEntry("Push fixture", string.Empty, string.Empty, false, false, string.Empty, 100, 0);
                    ClipEntry copied = null;
                    using (var form = CreateTestHistoryForm(store, () => new List<ClipboardEventSummary>(),
                        new AppSettings { DuplicateMode = "KeepBoth" }, entry => copied = entry))
                    {
                        const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
                        var list = (ListView)typeof(HistoryForm).GetField("list", instance).GetValue(form);
                        var storageLock = typeof(ClipStore).GetField("sync", instance).GetValue(store);
                        form.Show();
                        list.Items[0].Selected = true;
                        var original = (ClipEntry)list.Items[0].Tag;
                        lock (storageLock)
                        {
                            var push = new KeyEventArgs(Keys.Control | Keys.P);
                            typeof(HistoryForm).GetMethod("ListKeyDown", instance).Invoke(form, new object[] { list, push });
                            Assert(push.Handled && copied == null && ClipDatabaseFile.Load(path).Entries.Count == 1,
                                "Ctrl+P saved or copied synchronously while storage was busy.");
                            var escape = new KeyEventArgs(Keys.Escape);
                            typeof(HistoryForm).GetMethod("OnKeyDown", instance).Invoke(form, new object[] { escape });
                            Assert(escape.Handled && !form.Visible, "Escape did not close History while the push was pending.");
                        }
                        Assert(WaitUntil(() => { Application.DoEvents(); return copied != null; }, 5000),
                            "The completed push did not copy the originally selected entry.");
                        var entries = ClipDatabaseFile.Load(path).Entries;
                        Assert(!form.Visible && copied.Id == original.Id && entries.Count == 2 &&
                            entries.Any(entry => entry.Id != original.Id && entry.Text == original.Text),
                            "The push did not preserve Keep Both or it reopened History after Escape.");
                    }
                }
            }
            finally { Directory.Delete(directory, true); }
        }

        private static void HistoryTransformationsSaveInBackground()
        {
            var directory = NewRegressionDirectory();
            try
            {
                var path = Path.Combine(directory, "history.clipdb");
                using (var store = new ClipStore(path))
                using (var form = CreateTestHistoryForm(store, () => new List<ClipboardEventSummary>()))
                {
                    const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
                    var original = store.AddText("https://example.com/?utm_source=test", "KeepBoth", 100, 0);
                    var list = (ListView)typeof(HistoryForm).GetField("list", instance).GetValue(form);
                    var storageLock = typeof(ClipStore).GetField("sync", instance).GetValue(store);
                    form.Reload();
                    form.Show();
                    list.Items[0].Selected = true;
                    lock (storageLock)
                    {
                        var cleanup = new KeyEventArgs(Keys.Control | Keys.Shift | Keys.R);
                        typeof(HistoryForm).GetMethod("ListKeyDown", instance).Invoke(form, new object[] { list, cleanup });
                        Assert(cleanup.Handled && ClipDatabaseFile.Load(path).Entries.Single().Text == original.Text,
                            "Remove URL tracking saved on the History UI thread.");
                        var escape = new KeyEventArgs(Keys.Escape);
                        typeof(HistoryForm).GetMethod("OnKeyDown", instance).Invoke(form, new object[] { escape });
                        Assert(escape.Handled && !form.Visible, "Escape could not close History before the transform saved.");
                    }
                    var pending = form.PendingHistoryChange;
                    Assert(WaitUntil(() => { Application.DoEvents(); return pending.IsCompleted; }, 5000),
                        "The transformation worker did not finish.");
                    pending.GetAwaiter().GetResult();
                    Application.DoEvents();
                    Assert(ClipDatabaseFile.Load(path).Entries.Single().Text == "https://example.com/", "The transformed URL was not saved.");
                    Assert(!form.Visible, "A completed transformation reopened History.");
                }
            }
            finally { Directory.Delete(directory, true); }
        }

        private static void ChangingGroupSavesInBackground()
        {
            var directory = NewRegressionDirectory();
            try
            {
                var path = Path.Combine(directory, "history.clipdb");
                using (var store = new ClipStore(path))
                using (var form = CreateTestHistoryForm(store, () => new List<ClipboardEventSummary>()))
                using (var submit = new System.Windows.Forms.Timer { Interval = 25 })
                {
                    const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
                    store.AddText("Entry to group", "KeepBoth", 100, 0);
                    var list = (ListView)typeof(HistoryForm).GetField("list", instance).GetValue(form);
                    var storageLock = typeof(ClipStore).GetField("sync", instance).GetValue(store);
                    form.Reload();
                    form.Show();
                    list.Items[0].Selected = true;
                    submit.Tick += (sender, args) =>
                    {
                        var prompt = Application.OpenForms.OfType<GroupPromptForm>().FirstOrDefault();
                        if (prompt == null) return;
                        submit.Stop();
                        prompt.Controls.OfType<TextBox>().Single().Text = "Work";
                        prompt.AcceptButton.PerformClick();
                    };
                    lock (storageLock)
                    {
                        submit.Start();
                        typeof(HistoryForm).GetMethod("GroupSelectedEntries", instance).Invoke(form, null);
                        Assert(!submit.Enabled && string.IsNullOrEmpty(ClipDatabaseFile.Load(path).Entries.Single().Group),
                            "The group change saved on the History UI thread.");
                        var escape = new KeyEventArgs(Keys.Escape);
                        typeof(HistoryForm).GetMethod("OnKeyDown", instance).Invoke(form, new object[] { escape });
                        Assert(escape.Handled && !form.Visible, "Escape did not close History before the group change saved.");
                    }
                    var pending = form.PendingHistoryChange;
                    Assert(WaitUntil(() => { Application.DoEvents(); return pending.IsCompleted; }, 5000),
                        "The group change worker did not finish.");
                    pending.GetAwaiter().GetResult();
                    Application.DoEvents();
                    Assert(ClipDatabaseFile.Load(path).Entries.Single().Group == "Work" && !form.Visible,
                        "The new group was not saved or History was reopened.");
                }
            }
            finally { Directory.Delete(directory, true); }
        }

        private static void FileHistoryDeletionSavesInBackground()
        {
            var directory = NewRegressionDirectory();
            try
            {
                var path = Path.Combine(directory, "files.clipdb");
                using (var fileStore = new FileClipboardEventStore(path, () => string.Empty))
                using (var store = new ClipStore(Path.Combine(directory, "history.clipdb")))
                {
                    var eventEntry = fileStore.Add(new ClipboardEventSummary
                    {
                        CapturedAt = DateTime.Now,
                        Operation = "Copy",
                        Files = new List<string> { Path.Combine(directory, "fixture.txt") },
                        FileCount = 1
                    });
                    using (var form = CreateTestHistoryForm(store, fileStore.GetEvents,
                        new AppSettings { ConfirmDeletions = false }, deleteFileEvents: fileStore.DeleteMany))
                    {
                        const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
                        var list = (ListView)typeof(HistoryForm).GetField("fileEventsList", instance).GetValue(form);
                        var storageLock = typeof(FileClipboardEventStore).GetField("sync", instance).GetValue(fileStore);
                        form.SelectHistoryTabForOpen(HistoryTabs.Files);
                        form.Show();
                        list.Items[0].Selected = true;
                        lock (storageLock)
                        {
                            var delete = new KeyEventArgs(Keys.Delete);
                            typeof(HistoryForm).GetMethod("FileEventsListKeyDown", instance).Invoke(form, new object[] { list, delete });
                            Assert(delete.Handled && fileStore.GetEvents().Any(entry => entry.Id == eventEntry.Id),
                                "File history deletion saved on the UI thread.");
                            var escape = new KeyEventArgs(Keys.Escape);
                            typeof(HistoryForm).GetMethod("OnKeyDown", instance).Invoke(form, new object[] { escape });
                            Assert(escape.Handled && !form.Visible, "Escape did not close File History before the deletion saved.");
                        }
                        var pending = form.PendingHistoryChange;
                        Assert(WaitUntil(() => { Application.DoEvents(); return pending.IsCompleted; }, 5000),
                            "The file history worker did not finish.");
                        pending.GetAwaiter().GetResult();
                        Application.DoEvents();
                        Assert(fileStore.GetEvents().Count == 0 && !form.Visible, "The deletion was lost or reopened File History.");
                    }
                }
            }
            finally { Directory.Delete(directory, true); }
        }

        private static void HistoryWritesKeepOrderAfterFailure()
        {
            var queue = new HistoryWriteQueue();
            var order = new List<int>();
            var first = queue.Enqueue<int>(() => { order.Add(1); throw new InvalidOperationException("Expected test failure."); });
            var second = queue.Enqueue(() => { order.Add(2); return true; });
            Assert(queue.Drain().Wait(5000), "A failed write prevented later work from completing.");
            Assert(first.Exception != null && second.GetAwaiter().GetResult() && order.SequenceEqual(new[] { 1, 2 }),
                "The history worker did not preserve submission order.");
        }

        private static void QuickPasteCanDeferBusyHistoryLookups()
        {
            var directory = NewRegressionDirectory();
            try
            {
                using (var store = new ClipStore(Path.Combine(directory, "history.clipdb")))
                using (var entered = new ManualResetEventSlim())
                using (var unblock = new ManualResetEventSlim())
                {
                    var clip = store.AddManualEntry("Quick Paste target", string.Empty, string.Empty, false, false, string.Empty, 100, 0);
                    var storageLock = typeof(ClipStore).GetField("sync", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(store);
                    var worker = new Thread(() =>
                    {
                        lock (storageLock)
                        {
                            entered.Set();
                            unblock.Wait();
                        }
                    });
                    worker.Start();
                    try
                    {
                        Assert(entered.Wait(5000), "Test storage worker did not acquire the history lock.");
                        ClipEntry found;
                        Assert(!store.TryGetEntryById(clip.Id, out found) && found == null,
                            "A busy history lookup must defer instead of returning a stale clipboard entry.");
                    }
                    finally
                    {
                        unblock.Set();
                        worker.Join();
                    }
                    ClipEntry ready;
                    Assert(store.TryGetEntryById(clip.Id, out ready) && ready != null && ready.Text == clip.Text,
                        "The lookup could not find the current clipboard entry after storage became available.");
                    Assert(store.TryGetEntryById("missing", out ready) && ready == null,
                        "A missing target was incorrectly reported as busy.");
                }
            }
            finally { Directory.Delete(directory, true); }
        }

        private static void HistoryMovesQueueBehindStorage()
        {
            foreach (var descending in new[] { false, true })
            {
                var directory = NewRegressionDirectory();
                try
                {
                    var path = Path.Combine(directory, "history.clipdb");
                    using (var store = new ClipStore(path))
                    {
                        for (var i = 0; i < 5; i++)
                            store.AddManualEntry("Move fixture " + i, string.Empty, string.Empty, false, false, string.Empty, 100, 0);
                        var original = store.GetEntries("Manual", "All", descending);
                        var moved = original[2];
                        using (var form = CreateTestHistoryForm(store, () => new List<ClipboardEventSummary>(),
                            new AppSettings { SortMode = "Manual", SortDescending = descending }))
                        {
                            const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
                            var list = (ListView)typeof(HistoryForm).GetField("list", instance).GetValue(form);
                            var move = typeof(HistoryForm).GetMethod("MoveSelected", instance);
                            var storageLock = typeof(ClipStore).GetField("sync", instance).GetValue(store);
                            form.Show();
                            var movedRow = list.Items[2];
                            var unaffectedRow = list.Items[4];
                            list.SelectedItems.Clear();
                            list.Items[2].Selected = true;
                            list.Items[2].Focused = true;
                            lock (storageLock)
                            {
                                move.Invoke(form, new object[] { -1 });
                                move.Invoke(form, new object[] { -1 });
                                Assert(((ClipEntry)list.Items[2].Tag).Id == moved.Id,
                                    "Move rebuilt History synchronously while storage was busy.");
                            }
                            Assert(WaitUntil(() => { Application.DoEvents(); return ((ClipEntry)list.Items[0].Tag).Id == moved.Id; }, 5000),
                                "Two queued Up commands did not move the entry up twice in the displayed order.");
                            Assert(list.SelectedItems.Count == 1 && list.Items[0].Selected && list.Items[0].Focused,
                                "Completed moves did not preserve selection and keyboard focus.");
                            Assert(ReferenceEquals(list.Items[0], movedRow) && ReferenceEquals(list.Items[4], unaffectedRow),
                                "Moving the selection recreated native history rows.");
                            var saved = ClipDatabaseFile.Load(path).Entries;
                            var persisted = descending
                                ? saved.OrderByDescending(entry => entry.ManualOrder)
                                : saved.OrderBy(entry => entry.ManualOrder);
                            Assert(persisted.Select(entry => entry.Id).SequenceEqual(
                                new[] { moved.Id, original[0].Id, original[1].Id, original[3].Id, original[4].Id }),
                                "The displayed order and saved manual order disagree.");
                        }
                    }
                }
                finally { Directory.Delete(directory, true); }
            }
        }

        private static void DeletingHistoryRowsPreservesSurvivingNativeRows()
        {
            var directory = NewRegressionDirectory();
            try
            {
                using (var store = new ClipStore(Path.Combine(directory, "history.clipdb")))
                {
                    for (var i = 0; i < 4; i++)
                        store.AddManualEntry("Deletion fixture " + i, string.Empty, string.Empty, false, false, string.Empty, 100, 0);
                    using (var form = CreateTestHistoryForm(store, () => new List<ClipboardEventSummary>()))
                    {
                        var list = (ListView)typeof(HistoryForm)
                            .GetField("list", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(form);
                        var rows = list.Items.Cast<ListViewItem>().ToList();
                        var deleted = new[] { ((ClipEntry)rows[0].Tag).Id, ((ClipEntry)rows[2].Tag).Id };

                        Assert(store.DeleteMany(deleted) == 2, "The fixture did not delete both entries.");
                        form.Reload();

                        Assert(list.Items.Count == 2, "The history view kept deleted rows.");
                        Assert(ReferenceEquals(rows[1], list.Items[0]) && ReferenceEquals(rows[3], list.Items[1]),
                            "Deleting rows rebuilt the remaining native controls.");
                        Assert(list.Items.Cast<ListViewItem>().All(row => !deleted.Contains(((ClipEntry)row.Tag).Id)),
                            "A surviving row pointed to the wrong clip.");
                    }
                }
            }
            finally { Directory.Delete(directory, true); }
        }

        private static HistoryForm CreateTestHistoryForm(
            ClipStore store,
            Func<List<ClipboardEventSummary>> recentClipboardEvents,
            AppSettings settings = null,
            Action<ClipEntry> copyEntry = null,
            Func<List<string>, int> deleteFileEvents = null)
        {
            return new HistoryForm(
                store,
                settings ?? new AppSettings(),
                () => { },
                () => { },
                copyEntry ?? (entry => { }),
                entries => { },
                (text, entries) => true,
                () => { },
                () => { },
                recentClipboardEvents,
                deleteFileEvents ?? (ids => 0),
                () => 0,
                () => 0,
                id => false,
                (ids, offset) => { },
                () => () => true,
                () => { },
                () => { },
                () => { },
                () => { },
                () => { },
                () => string.Empty,
                () => "Ready. Using local or shared-folder history.");
        }

        private static void NameAndContentCopyFormattingIsDeterministic()
        {
            var entries = new[]
            {
                new ClipEntry { Name = " Release notes ", Text = "https://example.com/release" },
                new ClipEntry { Text = "Unnamed text" }
            };
            Assert(
                HistoryForm.BuildNameAndContentText(entries) == "Release notes\r\nhttps://example.com/release\r\n\r\nUnnamed text",
                "Name and content copy did not place the name before its content or separate entries with one blank line.");

            var template = new ClipEntry { Name = "Year", Text = "{{year_full}}", IsTemplate = true };
            Assert(
                HistoryForm.BuildNameAndContentText(new[] { template }) == "Year\r\n" + DateTime.Now.Year.ToString(CultureInfo.InvariantCulture),
                "Name and content copy did not resolve template text at use time.");
            Assert(
                HistoryForm.BuildNameAndContentText(entries, "\r\n") == "Release notes\r\nhttps://example.com/release\r\nUnnamed text",
                "Name and content copy did not honour the selected separator.");
        }

        private static void MultipleEntrySeparatorsAreConfigurable()
        {
            Assert(new AppSettings().MultipleEntrySeparatorMode == "BlankLine",
                "Multiple-entry copy must retain its conservative blank-line default.");
            Assert(JsonUtil.Deserialize<AppSettings>("{}").MultipleEntrySeparatorMode == "BlankLine",
                "Settings created before the separator preference did not retain the default.");
            Assert(MultipleEntrySeparator.Resolve("None", "ignored") == string.Empty,
                "No separator inserted unexpected text.");
            Assert(MultipleEntrySeparator.Resolve("NewLine", "") == Environment.NewLine,
                "New-line separation was not available.");
            Assert(MultipleEntrySeparator.Resolve("BlankLine", "") == Environment.NewLine + Environment.NewLine,
                "Blank-line separation was not available.");
            Assert(MultipleEntrySeparator.Resolve("Custom", "\\n--\\t") == "\n--\t",
                "Custom multiple-entry separator escapes were not decoded.");
        }

        private static void ClipMergeRequiresMatchingSecondEvent()
        {
            var detector = new ClipMergeDetector();
            var first = Observation(ClipMergeKind.Text, "Paragraph A", "Writer", "", "a");
            Assert(!detector.Observe(first, 1000, true, 500, false).ShouldMerge, "The first observed clipboard item merged without a base.");
            detector.SetCurrentHistoryId("a");
            var secondSelection = Observation(ClipMergeKind.Text, "Paragraph B", "Writer", "", "b");
            Assert(!detector.Observe(secondSelection, 5000, true, 500, false).ShouldMerge, "The first tap on a new selection merged.");
            detector.SetCurrentHistoryId("b");
            var decision = detector.Observe(Observation(ClipMergeKind.Text, "Paragraph B", "Writer", "", ""), 5450, true, 500, false);
            Assert(decision.ShouldMerge, "A matching second tap inside the window did not merge.");
            Assert(decision.Base.HistoryId == "a" && decision.FirstTap.HistoryId == "b", "ClipMerge lost the base or partial history identity.");

            detector.Reset();
            detector.Observe(Observation(ClipMergeKind.Text, "A", "Writer", "", ""), 1000, true, 500, false);
            detector.Observe(Observation(ClipMergeKind.Text, "B", "Writer", "", ""), 2000, true, 500, false);
            Assert(!detector.Observe(Observation(ClipMergeKind.Text, "B", "Browser", "", ""), 2200, true, 500, false).ShouldMerge,
                "Matching text from a different application merged.");
            Assert(!detector.Observe(Observation(ClipMergeKind.Text, "B", "Writer", "", ""), 5000, true, 500, false).ShouldMerge,
                "A clipboard repeat outside the merge window merged.");
        }

        private static void ClipboardNotificationStateRejectsDuplicateWindowsNotifications()
        {
            var state = new ClipboardNotificationState();
            Assert(state.ShouldProcess(1940, false), "The first clipboard sequence was rejected.");
            Assert(!state.ShouldProcess(1940, false),
                "A repeated Windows notification for the same clipboard sequence was processed twice.");
            Assert(state.ShouldProcess(1949, false), "A genuinely new clipboard sequence was rejected.");
            Assert(state.ShouldProcess(1949, true),
                "Flood recovery could not replay the latest suppressed clipboard sequence.");
            Assert(!state.ShouldProcess(1949, false),
                "A notification repeated after flood recovery was processed again.");
            Assert(state.ShouldProcess(0, false),
                "A clipboard event without an available sequence identifier was rejected.");
        }

        private static void ClipboardNotificationsSettleOnNewestSequence()
        {
            var state = new ClipboardNotificationState();
            state.Observe(1941);
            state.Observe(1947);
            state.Observe(1949);
            Assert(state.TakePending() == 1949,
                "A burst of notifications did not settle on its newest clipboard sequence.");
            Assert(state.TakePending() == 0,
                "A settled clipboard notification remained pending for a second capture.");
        }

        private static void InternalClipboardSuppressionDoesNotLeak()
        {
            var state = new ClipboardNotificationState();
            state.Ignore(2100);
            Assert(!state.ShouldProcess(2100, false),
                "Clipman's own clipboard sequence was not suppressed.");

            state.Ignore(2110);
            Assert(state.ShouldProcess(2111, false),
                "A later external clipboard sequence was swallowed by stale internal suppression.");
            Assert(state.ShouldProcess(2112, false),
                "Internal clipboard suppression remained active after an external copy.");
        }

        private static void ClipboardApplicationCompatibilityIsCentralised()
        {
            Assert(ClipboardApplicationCompatibility.ForProcess("writer").DuplicateNotificationMilliseconds == 60,
                "An ordinary application did not use the conservative duplicate-notification window.");
            Assert(ClipboardApplicationCompatibility.ForProcess("firefox").DuplicateNotificationMilliseconds == 500,
                "Firefox did not receive its known delayed-notification compatibility window.");
            Assert(ClipboardApplicationCompatibility.ForProcess("THUNDERBIRD").DuplicateNotificationMilliseconds == 500,
                "Thunderbird compatibility matching was case-sensitive.");
            Assert(ClipboardApplicationCompatibility.ForProcess("firefox").AcceptChangingSequenceIdentifiers,
                "Firefox did not retain its changing-sequence compatibility rule.");
            Assert(!ClipboardApplicationCompatibility.ForProcess("writer").AcceptChangingSequenceIdentifiers,
                "An ordinary application was allowed to combine different clipboard sequences.");
        }

        private static void ClipboardFloodProtectionIsSourceSpecificAndRecovers()
        {
            var guards = new ClipboardFloodGuardRegistry(4, 2, 100, 50);
            Assert(guards.Observe("noisy", 0) == ClipboardFloodDecision.Allow,
                "A source was suppressed before reaching the configured limit.");
            Assert(guards.Observe("noisy", 10) == ClipboardFloodDecision.Allow,
                "A source was suppressed at the configured limit rather than above it.");
            Assert(guards.Observe("noisy", 20) == ClipboardFloodDecision.SuppressStarted,
                "A rapid third event did not start source-specific suppression.");
            Assert(guards.Observe("quiet", 25) == ClipboardFloodDecision.Allow,
                "One noisy application suppressed an unrelated application.");
            Assert(guards.Observe("noisy", 30) == ClipboardFloodDecision.SuppressContinued,
                "Continued noise was allowed during the quiet period.");
            Assert(guards.ActiveSources(30).SequenceEqual(new[] { "noisy" }),
                "Diagnostics did not report the suppressed source.");
            Assert(guards.ActiveSources(80).Count == 0,
                "A source remained marked as suppressed after the quiet period.");
            Assert(guards.Observe("noisy", 80) == ClipboardFloodDecision.Allow,
                "A source did not recover after its quiet period.");
            Assert(guards.SuppressionCount == 1 && guards.SuppressedEventCount == 2,
                "Registry-level flood diagnostics did not count suppression accurately.");
        }

        private static void ClipMergeRejectsUnsafeCombinations()
        {
            var detector = new ClipMergeDetector();
            detector.Observe(Observation(ClipMergeKind.Text, "A", "Writer", "", ""), 1000, true, 500, false);
            detector.Observe(Observation(ClipMergeKind.Files, "one", "Explorer", "Copy", ""), 2000, true, 500, false);
            Assert(!detector.Observe(Observation(ClipMergeKind.Files, "one", "Explorer", "Copy", ""), 2200, true, 500, false).ShouldMerge,
                "A file selection merged onto text.");

            detector.Reset();
            detector.Observe(Observation(ClipMergeKind.Files, "base", "Explorer", "Move", ""), 1000, true, 500, false);
            detector.Observe(Observation(ClipMergeKind.Files, "next", "Explorer", "Copy", ""), 2000, true, 500, false);
            Assert(!detector.Observe(Observation(ClipMergeKind.Files, "next", "Explorer", "Copy", ""), 2200, true, 500, false).ShouldMerge,
                "Copy files merged onto a cut clipboard.");

            detector.Reset();
            detector.Observe(Observation(ClipMergeKind.Text, "A", "Writer", "", ""), 1000, true, 500, false);
            detector.Observe(Observation(ClipMergeKind.Text, "B", "Writer", "", ""), 2000, true, 500, false);
            Assert(!detector.Observe(Observation(ClipMergeKind.Text, "B", "Writer", "", ""), 2200, true, 500, true).ShouldMerge,
                "A deliberate one-shot save activated ClipMerge.");
        }

        private static void ClipMergeCoalescesDuplicatesAndRejectsStaleCuts()
        {
            var detector = new ClipMergeDetector();
            detector.Observe(Observation(ClipMergeKind.Text, "A", "Writer", "", "a"), 1000, true, 500, false);
            detector.SetCurrentHistoryId("a");
            var firstCopy = Observation(ClipMergeKind.Text, "B", "Writer", "", "b");
            firstCopy.ChangeIdentifier = 20;
            detector.Observe(firstCopy, 2000, true, 500, false);
            detector.SetCurrentHistoryId("b");
            var repeatedNotification = Observation(ClipMergeKind.Text, "B", "Writer", "", "");
            repeatedNotification.ChangeIdentifier = 20;
            var duplicate = detector.Observe(repeatedNotification, 2040, true, 500, false);
            Assert(duplicate.SuppressDuplicate && !duplicate.ShouldMerge,
                "One copy command reported twice was treated as a deliberate ClipMerge gesture.");
            var secondCopy = Observation(ClipMergeKind.Text, "B", "Writer", "", "");
            secondCopy.ChangeIdentifier = 21;
            var deliberateSecondCopy = detector.Observe(secondCopy, 2050, true, 500, false);
            Assert(deliberateSecondCopy.ShouldMerge,
                "A new clipboard sequence was suppressed merely because the deliberate second copy arrived quickly.");

            detector.Reset();
            detector.Observe(Observation(ClipMergeKind.Text, "A", "Thunderbird", "", "a"), 1000, true, 1000, false);
            detector.SetCurrentHistoryId("a");
            var mozillaFirst = Observation(ClipMergeKind.Text, "B", "Thunderbird", "", "b");
            mozillaFirst.ChangeIdentifier = 30;
            detector.Observe(mozillaFirst, 2000, true, 1000, false);
            detector.SetCurrentHistoryId("b");
            var mozillaAutomaticRepeat = Observation(ClipMergeKind.Text, "B", "Thunderbird", "", "");
            mozillaAutomaticRepeat.ChangeIdentifier = 31;
            Assert(detector.Observe(mozillaAutomaticRepeat, 2250, true, 1000, false).SuppressDuplicate,
                "Thunderbird's delayed second clipboard write was treated as a deliberate merge gesture.");
            var mozillaDeliberateRepeat = Observation(ClipMergeKind.Text, "B", "Thunderbird", "", "");
            mozillaDeliberateRepeat.ChangeIdentifier = 32;
            Assert(detector.Observe(mozillaDeliberateRepeat, 2800, true, 1000, false).ShouldMerge,
                "A later deliberate Mozilla copy remained blocked after the fixed duplicate guard expired.");

            var directory = Path.Combine(Path.GetTempPath(), "ClipmanCutMerge-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var oldPath = Path.Combine(directory, "old.txt");
                var newPath = Path.Combine(directory, "new.txt");
                File.WriteAllText(oldPath, "old");
                File.WriteAllText(newPath, "new");

                detector.Reset();
                var firstCut = Observation(ClipMergeKind.Files, "old", "Explorer", "Move", "old");
                firstCut.ChangeIdentifier = 30;
                detector.Observe(firstCut, 3000, true, 500, false);
                var repeatedCutObservation = Observation(ClipMergeKind.Files, "old", "Explorer", "Move", "");
                repeatedCutObservation.ChangeIdentifier = 30;
                var repeatedCut = detector.Observe(repeatedCutObservation, 3100, true, 500, false);
                Assert(!repeatedCut.ShouldMerge && repeatedCut.SuppressDuplicate,
                    "A duplicate cut notification was not coalesced.");
                var nextCut = Observation(ClipMergeKind.Files, "new", "Explorer", "Move", "new");
                nextCut.ChangeIdentifier = 40;
                detector.Observe(nextCut, 4000, true, 500, false);
                var repeatedNextCut = Observation(ClipMergeKind.Files, "new", "Explorer", "Move", "");
                repeatedNextCut.ChangeIdentifier = 41;
                var liveCutMerge = detector.Observe(repeatedNextCut, 4010, true, 500, false);
                Assert(liveCutMerge.ShouldMerge, "Two live cut selections could not enter ClipMerge.");
                Assert(ClipMergeFilePolicy.AreSourcesAvailable(new[] { oldPath, newPath }), "Existing cut sources were rejected.");
                File.Delete(oldPath);
                Assert(!ClipMergeFilePolicy.AreSourcesAvailable(new[] { oldPath, newPath }), "A moved cut source was still considered mergeable.");
                detector.RetainFirstTap(liveCutMerge.FirstTap);
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void ClipMergeSettingsAreConservative()
        {
            var settings = new AppSettings();
            Assert(!settings.ClipMergeEnabled, "ClipMerge must default to off.");
            Assert(settings.ConfirmWebsiteTitleRequests, "Manual website-title requests must ask by default.");
            Assert(!settings.AutoNameCopiedWebsiteLinks, "Automatic website-title naming must default to off.");
            Assert(settings.ClipMergeWindowMilliseconds == 500, "ClipMerge must default to a 500 millisecond window.");
            Assert(ClipMergeDetector.NormalizeWindow(1) == 200 && ClipMergeDetector.NormalizeWindow(9999) == 2000,
                "ClipMerge window bounds are not enforced.");
            Assert(ClipMergeDetector.ResolveSeparator("NewLine", "") == Environment.NewLine, "The default separator is not one new line.");
            Assert(ClipMergeDetector.ResolveSeparator("Custom", "\\n--\\t") == "\n--\t", "Custom separator escapes were not decoded.");
        }

        private static void BbcTrackingCleanupPreservesOtherParameters()
        {
            const string article = "https://www.bbc.co.uk/news/articles/c6j4rr48158do";
            const string tracking = "?at_ptr_name=facebook_page&at_format=link&at_link_origin=BBC_Nottingham" +
                "&at_campaign_type=owned&at_bbc_team=editorial&at_link_id=fixture&at_link_type=web_link" +
                "&at_campaign=Social_Flow&at_medium=social&app-referrer=deep-link";
            Assert(UrlTrackingCleaner.CleanText(article + tracking) == article, "The BBC article retained tracking data.");
            Assert(UrlTrackingCleaner.CleanForSharing(article + tracking + "&page=2#details") == article + "?page=2#details",
                "Cleaning removed the article query or fragment.");
            Assert(UrlTrackingCleaner.CleanText("https://bbc.com/news?%41T_medium=social") == "https://bbc.com/news",
                "An encoded BBC tracking key was not removed.");
            const string other = "https://bbc.co.uk.example.com/?at_format=link&app-referrer=deep-link";
            Assert(UrlTrackingCleaner.CleanText(other) == other, "BBC-specific parameters were stripped on another host.");
        }

        private static void TimedOutSharedUpdateRestartsPreviousBuild()
        {
            var root = Path.Combine(Path.GetTempPath(), "ClipmanSharedRestart-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var executable = Path.Combine(root, "clipman.exe");
            var statePath = Path.Combine(root, "state.json");
            var result = Path.Combine(root, SharedRestartProbeFile + ".result");
            var newerBuild = BuildInfo.BuildStampUtcMs + 1000;
            var wait = typeof(Program).GetMethod("WaitRestartFromCommandLine", BindingFlags.NonPublic | BindingFlags.Static);
            var arguments = new[] { "--restart-exe", executable, "--restart-working-dir", root,
                "--restart-state", statePath, "--restart-current-build", BuildInfo.BuildStampUtcMs.ToString(),
                "--restart-timeout-ms", "100" };
            try
            {
                File.WriteAllText(Path.Combine(root, SharedRestartProbeFile), string.Empty);
                File.Copy(Assembly.GetExecutingAssembly().Location, executable);
                var state = new SharedUpdateState
                {
                    BuildStampUtcMs = newerBuild,
                    ExeSha256 = new string('a', 64),
                    UpdatedByMachine = "Other machine"
                };
                JsonUtil.SaveAtomic(statePath, state);
                wait.Invoke(null, new object[] { arguments });
                var timer = System.Diagnostics.Stopwatch.StartNew();
                while (!File.Exists(result) && timer.ElapsedMilliseconds < 3000)
                {
                    Thread.Sleep(20);
                }
                Assert(File.Exists(result), "When the new executable failed to sync, Clipman stayed closed.");
                var launched = File.ReadAllLines(result);
                try
                {
                    using (var child = System.Diagnostics.Process.GetProcessById(int.Parse(launched[0])))
                    {
                        Assert(child.WaitForExit(2000), "The restart probe did not exit.");
                    }
                }
                catch (ArgumentException) { }
                Assert(launched.Skip(1).SequenceEqual(new[] { "--shared-update-waited-build", newerBuild.ToString() }),
                    "Restarting did not remember the update that had already timed out.");
                Assert(SharedUpdateStateStore.ShouldStandDownForBuild(state, 0) &&
                    !SharedUpdateStateStore.ShouldStandDownForBuild(state, newerBuild),
                    "Clipman repeated a wait that had already timed out.");
                state.BuildStampUtcMs++;
                Assert(SharedUpdateStateStore.ShouldStandDownForBuild(state, newerBuild),
                    "Clipman ignored a subsequent shared build.");

                File.Delete(result);
                File.AppendAllText(executable, "changed executable");
                wait.Invoke(null, new object[] { arguments });
                Thread.Sleep(200);
                Assert(!File.Exists(result), "The timed-out updater restarted an unverified executable.");
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        private static void SharedExecutableUpdatesRequireInstallLocalSettings()
        {
            var root = Path.Combine(Path.GetTempPath(), "ClipmanSharedUpdate-" + Guid.NewGuid().ToString("N"));
            var appDirectory = Path.Combine(root, "Clipman");
            var executablePath = Path.Combine(appDirectory, "clipman.exe");
            var localSettings = Path.Combine(appDirectory, "Settings");
            var externalSettings = Path.Combine(root, "Syncthing", "Clipman");
            Directory.CreateDirectory(appDirectory);
            Directory.CreateDirectory(localSettings);
            Directory.CreateDirectory(externalSettings);
            File.WriteAllText(executablePath, "test executable");
            try
            {
                Assert(SharedUpdateStateStore.CanCoordinateExecutable(localSettings, executablePath),
                    "Install-local Settings was not allowed to coordinate its executable.");
                Assert(!SharedUpdateStateStore.CanCoordinateExecutable(externalSettings, executablePath),
                    "A separately synchronized data folder was allowed to coordinate a local executable.");

                SharedUpdateStateStore.PublishCurrentBuild(externalSettings, executablePath);
                Assert(!File.Exists(SharedUpdateStateStore.StatePath(externalSettings)),
                    "A separately synchronized data folder received executable update state.");

                JsonUtil.SaveAtomic(SharedUpdateStateStore.StatePath(externalSettings), new SharedUpdateState
                {
                    BuildStampUtcMs = BuildInfo.BuildStampUtcMs + 1000,
                    ExeSha256 = "a newer executable hash",
                    UpdatedByMachine = "Other machine"
                });
                SharedUpdateState ignoredState;
                string ignoredReason;
                Assert(!SharedUpdateStateStore.ShouldRestartForState(externalSettings, executablePath, out ignoredState, out ignoredReason) && ignoredState == null,
                    "Newer state in a separate data folder could still stop the local client.");

                SharedUpdateStateStore.PublishCurrentBuild(localSettings, executablePath);
                var localState = SharedUpdateStateStore.Load(localSettings);
                Assert(localState.BuildStampUtcMs == BuildInfo.BuildStampUtcMs && !string.IsNullOrWhiteSpace(localState.ExeSha256),
                    "Install-local executable state did not publish normally.");

                JsonUtil.SaveAtomic(SharedUpdateStateStore.StatePath(localSettings), new SharedUpdateState
                {
                    BuildStampUtcMs = BuildInfo.BuildStampUtcMs + 1000,
                    UpdatedByMachine = "Other machine"
                });
                SharedUpdateState newerState;
                string newerReason;
                Assert(SharedUpdateStateStore.ShouldRestartForState(localSettings, executablePath, out newerState, out newerReason),
                    "Install-local newer state no longer requests a restart.");

                var syncthingConflict = Path.Combine(localSettings, "clipman-shared-state.sync-conflict-20260806-120000-OTHER.json");
                JsonUtil.SaveAtomic(syncthingConflict, new SharedUpdateState
                {
                    BuildStampUtcMs = BuildInfo.BuildStampUtcMs + 2000,
                    UpdatedAtUtcMs = TimeUtil.NowUnixMs() + 1000,
                    UpdatedByMachine = "Other machine"
                });
                var mergedState = SharedUpdateStateStore.Load(localSettings);
                Assert(mergedState.BuildStampUtcMs == BuildInfo.BuildStampUtcMs + 2000 && !File.Exists(syncthingConflict),
                    "A Syncthing shared-state conflict was not normalized.");

                File.WriteAllText(SharedUpdateStateStore.StatePath(localSettings), "{ incomplete json", Encoding.UTF8);
                var malformed = SharedUpdateStateStore.Load(localSettings);
                Assert(malformed != null && malformed.BuildStampUtcMs == 0,
                    "Malformed shared update state was not ignored safely.");
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        private static void ClipMergePreservesPinnedEntriesAndRemovesPartials()
        {
            var directory = Path.Combine(Path.GetTempPath(), "ClipmanWindowsRegression-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                using (var store = new ClipStore(Path.Combine(directory, "history.clipdb"), string.Empty, "Test device"))
                {
                    var pinnedBase = store.AddText("First", "KeepBoth", 100, 0);
                    store.SetPinned(pinnedBase.Id, true);
                    var partial = store.AddText("Second", "KeepBoth", 100, 0);
                    var saved = store.MergeCapturedText(pinnedBase.Id, partial.Id, "First\r\nSecond", 100, 0, "Writer");
                    var entries = store.GetEntries();
                    Assert(saved != null && saved.Id == partial.Id, "A pinned base was modified instead of using the unpinned partial entry.");
                    Assert(entries.Count == 2, "The pinned base or merged entry was lost.");
                    Assert(entries.Any(item => item.Id == pinnedBase.Id && item.Pinned && item.Text == "First"), "The pinned base changed during merge.");
                    Assert(entries.Any(item => item.Id == partial.Id && !item.Pinned && item.Text == "First\r\nSecond"), "The partial entry was not replaced by merged text.");
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static void ClipMergeCombinesFileEvents()
        {
            var directory = Path.Combine(Path.GetTempPath(), "ClipmanWindowsRegression-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var store = new FileClipboardEventStore(Path.Combine(directory, "file-history.json"), () => string.Empty);
                var first = store.Add(FileEvent("C:\\one.txt"));
                var partial = store.Add(FileEvent("C:\\two.txt"));
                var merged = FileEvent("C:\\one.txt", "C:\\two.txt");
                var saved = store.MergeCapturedEvents(first.Id, partial.Id, merged);
                var events = store.GetEvents();
                Assert(saved != null && saved.Id == first.Id, "The existing unpinned file event was not reused.");
                Assert(events.Count == 1, "The partial file event remained after merge.");
                Assert(events[0].Files.Count == 2 && events[0].Files.Contains("C:\\one.txt") && events[0].Files.Contains("C:\\two.txt"),
                    "The merged file event did not retain both unique paths.");
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static ClipboardEventSummary FileEvent(params string[] paths)
        {
            return new ClipboardEventSummary
            {
                CapturedAt = DateTime.Now,
                Source = "Explorer",
                Operation = "Copy",
                SourceMachine = "Test device",
                ContainsText = true,
                FileCount = paths.Length,
                Files = paths.ToList(),
                Formats = new List<string> { "FileDrop" }
            };
        }

        private static void QuickPasteSnapshotAvoidsOpaqueOleFormats()
        {
            var source = new GuardedClipboardDataObject();
            var snapshot = ClipmanApplicationContext.SnapshotClipboardData(source);

            Assert(snapshot != null, "The safe clipboard formats were not captured.");
            Assert((string)snapshot.GetData(DataFormats.UnicodeText, false) == "safe text",
                "Unicode text was not preserved by the Quick Paste snapshot.");
            Assert((string)snapshot.GetData(DataFormats.Rtf, false) == @"{\rtf1 safe}",
                "Rich Text was not preserved by the Quick Paste snapshot.");
            Assert(!source.UnsafeFormatRead,
                "Quick Paste attempted to materialize an opaque OLE clipboard format.");
            Assert(!source.FormatsEnumerated,
                "Quick Paste enumerated application-owned clipboard formats.");
        }

        private static ClipMergeObservation Observation(ClipMergeKind kind, string signature, string source, string operation, string historyId)
        {
            return new ClipMergeObservation
            {
                Kind = kind,
                Signature = signature,
                SourceApplication = source,
                Operation = operation,
                HistoryId = historyId,
                Payload = signature
            };
        }

        private static bool ContainsForbiddenLabelCharacter(string value)
        {
            for (var index = 0; index < value.Length; index++)
            {
                var character = value[index];
                if (char.IsHighSurrogate(character) && index + 1 < value.Length && char.IsLowSurrogate(value[index + 1]))
                {
                    index++;
                    continue;
                }
                if (character == '\uFFFD' || char.IsSurrogate(character)) return true;
                var category = char.GetUnicodeCategory(character);
                if (category == UnicodeCategory.Format || category == UnicodeCategory.Control ||
                    category == UnicodeCategory.LineSeparator || category == UnicodeCategory.ParagraphSeparator) return true;
            }
            return false;
        }

        private static void Run(string name, Action test)
        {
            try
            {
                test();
                Console.WriteLine("PASS: " + name);
            }
            catch (Exception ex)
            {
                failures++;
                Console.WriteLine("FAIL: " + name + ": " + ex.Message);
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void Expect<TException>(Action action) where TException : Exception
        {
            try
            {
                action();
            }
            catch (TException)
            {
                return;
            }
            throw new InvalidOperationException("Expected " + typeof(TException).Name + ".");
        }

        private sealed class RecoveringStorageServer : IDisposable
        {
            private readonly ManualResetEvent downloadResume = new ManualResetEvent(false);
            public bool StallDownloads { get; set; }

            public void ResumeDownloads()
            {
                StallDownloads = false;
                downloadResume.Set();
            }
            private readonly object sync = new object();
            private readonly HttpListener listener;
            private readonly Thread thread;
            private byte[] data;
            private string revision = "revision-1";
            private bool failNextUpload;
            private int successfulUploads;

            public RecoveringStorageServer(byte[] initialData)
            {
                data = initialData ?? new byte[0];
                var port = FindAvailablePort();
                Url = "http://127.0.0.1:" + port + "/";
                listener = new HttpListener();
                listener.Prefixes.Add(Url);
                listener.Start();
                thread = new Thread(Listen) { IsBackground = true, Name = "Clipman regression HTTP server" };
                thread.Start();
            }

            public string Url { get; private set; }

            public byte[] Data
            {
                get
                {
                    lock (sync)
                    {
                        return data.ToArray();
                    }
                }
            }

            public int SuccessfulUploads
            {
                get
                {
                    lock (sync)
                    {
                        return successfulUploads;
                    }
                }
            }

            public void FailNextUpload()
            {
                lock (sync)
                {
                    failNextUpload = true;
                }
            }

            private void Listen()
            {
                while (listener.IsListening)
                {
                    try
                    {
                        Handle(listener.GetContext());
                    }
                    catch (HttpListenerException)
                    {
                        return;
                    }
                    catch (ObjectDisposedException)
                    {
                        return;
                    }
                }
            }

            private void Handle(HttpListenerContext context)
            {
                try
                {
                    byte[] responseData;
                    string responseRevision;
                    lock (sync)
                    {
                        responseData = data.ToArray();
                        responseRevision = revision;
                    }

                    context.Response.Headers["X-Clipman-Revision"] = responseRevision;
                    if (string.Equals(context.Request.HttpMethod, "HEAD", StringComparison.OrdinalIgnoreCase))
                    {
                        context.Response.StatusCode = (int)HttpStatusCode.OK;
                        context.Response.ContentLength64 = responseData.LongLength;
                        return;
                    }

                    if (string.Equals(context.Request.HttpMethod, "GET", StringComparison.OrdinalIgnoreCase))
                    {
                        if (StallDownloads)
                        {
                            downloadResume.WaitOne();
                            return;
                        }
                        context.Response.StatusCode = (int)HttpStatusCode.OK;
                        context.Response.ContentLength64 = responseData.LongLength;
                        context.Response.OutputStream.Write(responseData, 0, responseData.Length);
                        return;
                    }

                    if (string.Equals(context.Request.HttpMethod, "PUT", StringComparison.OrdinalIgnoreCase))
                    {
                        byte[] uploaded;
                        using (var memory = new MemoryStream())
                        {
                            context.Request.InputStream.CopyTo(memory);
                            uploaded = memory.ToArray();
                        }

                        lock (sync)
                        {
                            if (failNextUpload)
                            {
                                failNextUpload = false;
                                context.Response.StatusCode = (int)HttpStatusCode.RequestEntityTooLarge;
                                return;
                            }

                            data = uploaded;
                            successfulUploads++;
                            revision = "revision-" + (successfulUploads + 1);
                            context.Response.Headers["X-Clipman-Revision"] = revision;
                        }
                        context.Response.StatusCode = (int)HttpStatusCode.OK;
                        context.Response.ContentLength64 = 0;
                        return;
                    }

                    context.Response.StatusCode = (int)HttpStatusCode.MethodNotAllowed;
                }
                finally
                {
                    context.Response.Close();
                }
            }

            private static int FindAvailablePort()
            {
                var socket = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
                socket.Start();
                try
                {
                    return ((System.Net.IPEndPoint)socket.LocalEndpoint).Port;
                }
                finally
                {
                    socket.Stop();
                }
            }

            public void Dispose()
            {
                downloadResume.Set();
                listener.Stop();
                listener.Close();
                if (!thread.Join(3000))
                {
                    throw new InvalidOperationException("The disposable Clipman server did not stop.");
                }
                downloadResume.Dispose();
            }
        }

        private sealed class PartialReadStream : MemoryStream
        {
            private readonly int maximumRead;

            public PartialReadStream(byte[] value, int maximumRead)
                : base(value)
            {
                this.maximumRead = maximumRead;
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                return base.Read(buffer, offset, Math.Min(count, maximumRead));
            }
        }

        private sealed class GuardedClipboardDataObject : IDataObject
        {
            public bool UnsafeFormatRead { get; private set; }
            public bool FormatsEnumerated { get; private set; }

            public object GetData(string format, bool autoConvert)
            {
                if (string.Equals(format, DataFormats.EnhancedMetafile, StringComparison.OrdinalIgnoreCase))
                {
                    UnsafeFormatRead = true;
                    throw new InvalidOperationException("Opaque OLE data must not be materialized.");
                }
                if (string.Equals(format, DataFormats.UnicodeText, StringComparison.OrdinalIgnoreCase)) return "safe text";
                if (string.Equals(format, DataFormats.Rtf, StringComparison.OrdinalIgnoreCase)) return @"{\rtf1 safe}";
                return null;
            }

            public object GetData(string format) { return GetData(format, true); }
            public object GetData(Type format) { return null; }

            public bool GetDataPresent(string format, bool autoConvert)
            {
                return string.Equals(format, DataFormats.UnicodeText, StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(format, DataFormats.Rtf, StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(format, DataFormats.EnhancedMetafile, StringComparison.OrdinalIgnoreCase);
            }

            public bool GetDataPresent(string format) { return GetDataPresent(format, true); }
            public bool GetDataPresent(Type format) { return false; }

            public string[] GetFormats(bool autoConvert)
            {
                FormatsEnumerated = true;
                return new[] { DataFormats.UnicodeText, DataFormats.Rtf, DataFormats.EnhancedMetafile };
            }

            public string[] GetFormats() { return GetFormats(true); }
            public void SetData(string format, bool autoConvert, object data) { throw new NotSupportedException(); }
            public void SetData(string format, object data) { throw new NotSupportedException(); }
            public void SetData(Type format, object data) { throw new NotSupportedException(); }
            public void SetData(object data) { throw new NotSupportedException(); }
        }
    }
}

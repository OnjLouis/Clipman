using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Threading.Tasks;

namespace Clipman
{
    internal sealed class PreferencesForm : Form
    {
        private readonly AppSettings settings;
        private readonly Func<AppSettings, Task> applySettings;
        private readonly Func<bool> openSyncRules;
        private readonly TextBox showHotkey;
        private readonly TextBox toggleHotkey;
        private readonly TextBox saveCurrentClipboardHotkey;
        private readonly TextBox quickClipHotkey;
        private readonly CheckBox confirmSingleModifierHotkeys;
        private readonly CheckBox removeDuplicates;
        private readonly ComboBox duplicateMode;
        private readonly CheckBox soundsEnabled;
        private readonly CheckBox clipMergeEnabled;
        private readonly NumericUpDown clipMergeWindow;
        private readonly ComboBox clipMergeSeparator;
        private readonly TextBox clipMergeCustomSeparator;
        private readonly ComboBox multipleEntrySeparator;
        private readonly TextBox multipleEntryCustomSeparator;
        private readonly CheckBox autoGroupByApp;
        private readonly CheckBox autoCopyLatestRemoteText;
        private readonly CheckBox pasteAfterEnter;
        private readonly CheckBox dynamicHistoryMode;
        private readonly CheckBox autoRemoveUrlTracking;
        private readonly CheckBox linksHistoryEnabled;
        private readonly CheckBox richTextHistoryEnabled;
        private readonly CheckBox includeImagesInRichText;
        private readonly CheckBox autoAddImageFilesToRichText;
        private readonly CheckBox saveListPosition;
        private readonly CheckBox active;
        private readonly TextBox deviceName;
        private readonly CheckBox confirmDeletions;
        private readonly CheckBox confirmWebsiteTitleRequests;
        private readonly CheckBox autoNameCopiedWebsiteLinks;
        private readonly CheckBox runAtStartup;
        private readonly CheckBox captureClipboardOnStartup;
        private readonly ComboBox updateCheckFrequency;
        private readonly CheckBox installUpdatesSilently;
        private readonly TabControl preferencesTabs;
        private readonly TextBox databasePath;
        private readonly ComboBox storageMode;
        private readonly TextBox serverUrl;
        private readonly TextBox serverToken;
        private readonly Label serverCaStatus;
        private readonly TextBox serverCaFingerprint;
        private readonly TextBox databasePassword;
        private readonly TextBox databasePasswordConfirm;
        private readonly CheckBox showDatabasePassword;
        private readonly CheckBox rememberDatabasePassword;
        private bool passwordClearRequested;
        private readonly Action<string> copySensitiveText;
        private readonly ShortcutButton closeButton;
        private readonly NumericUpDown maxHistoryEntries;
        private readonly NumericUpDown maxHistoryDays;
        private readonly CheckBox autoRemoveUnavailableFileHistoryEvents;
        private readonly NumericUpDown diagnosticsFileHistoryLimit;
        private readonly TextBox ignoredProcesses;
        private readonly CheckBox sendToEnabled;
        private readonly CheckBox showHistoryAfterSendTo;
        private readonly ComboBox sensitiveDataMode;
        private readonly CheckedListBox sensitiveDataPresets;
        private bool loading;
        private bool applying;
        private bool applyAgain;
        private bool closeAfterApply;
        private bool readyToClose;

        public PreferencesForm(AppSettings current, Func<AppSettings, Task> applySettings, Action<string> copySensitiveText, Func<bool> openSyncRules)
        {
            this.applySettings = applySettings;
            this.copySensitiveText = copySensitiveText;
            this.openSyncRules = openSyncRules;
            settings = CloneSettings(current);

            Text = "Clipman Preferences";
            StartPosition = FormStartPosition.CenterParent;
            Width = 800;
            Height = 610;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            KeyPreview = true;

            loading = true;

            preferencesTabs = new TabControl
            {
                Left = 10,
                Top = 10,
                Width = 760,
                Height = 515,
                Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom,
                AccessibleName = "Preference sections",
                AccessibleDescription = "Preference sections. Press Control 1 through Control 6 to switch tabs."
            };

            var general = new TabPage("General");
            var fileHistory = new TabPage("File history");
            var hotkeys = new TabPage("Hotkeys");
            var storage = new TabPage("Storage and Password");
            var integration = new TabPage("Startup and updates");
            var sensitiveData = new TabPage("Sensitive data");
            general.AccessibleDescription = "General preferences. Shortcut Ctrl+1.";
            fileHistory.AccessibleDescription = "File history preferences. Shortcut Ctrl+2.";
            hotkeys.AccessibleDescription = "Hotkeys preferences. Shortcut Ctrl+3.";
            storage.AccessibleDescription = "Storage and Password preferences. Shortcut Ctrl+4.";
            integration.AccessibleDescription = "Startup and updates preferences. Shortcut Ctrl+5.";
            sensitiveData.AccessibleDescription = "Sensitive data preferences. Shortcut Ctrl+6.";

            active = NewCheckBox("Clipboard monitoring &active", settings.Active);
            deviceName = NewTextBox(settings.DeviceName);
            deviceName.AccessibleName = "Device name";
            deviceName.AccessibleDescription = "Name recorded on new clipboard entries created by this device. Existing entries keep their original device name.";
            confirmDeletions = NewCheckBox("Confirm before deleting entr&ies", settings.ConfirmDeletions);
            confirmWebsiteTitleRequests = NewCheckBox("Ask before c&ontacting a website for its title", settings.ConfirmWebsiteTitleRequests);
            confirmWebsiteTitleRequests.AccessibleDescription = "When checked, the Use Website Title as Name command asks before contacting the selected public website. You can also turn this prompt off from its confirmation dialog.";
            autoNameCopiedWebsiteLinks = NewCheckBox("Automatically name copied website links from page &headings", settings.AutoNameCopiedWebsiteLinks);
            autoNameCopiedWebsiteLinks.AccessibleDescription = "When checked, newly copied unnamed public website links can be contacted once in the background to read their page title. Existing, imported, synchronized, private-looking and unsafe links are never scanned. This is off by default.";
            soundsEnabled = NewCheckBox("Play &sounds", settings.SoundsEnabled);
            clipMergeEnabled = NewCheckBox("T&urn on ClipMerge", settings.ClipMergeEnabled);
            clipMergeEnabled.AccessibleDescription = "When checked, copying the same text or file selection twice within the merge window appends it to the clipboard. This is off by default.";
            clipMergeWindow = NewNumeric(ClipMergeDetector.NormalizeWindow(settings.ClipMergeWindowMilliseconds), ClipMergeDetector.MinimumWindowMilliseconds, ClipMergeDetector.MaximumWindowMilliseconds, 50);
            clipMergeWindow.AccessibleName = "ClipMerge window in milliseconds";
            clipMergeSeparator = NewComboBox("ClipMerge text separator", new[] { "New line", "Blank line", "Space", "Comma and space", "Custom" }, DisplayClipMergeSeparator(settings.ClipMergeSeparatorMode));
            clipMergeCustomSeparator = NewTextBox(settings.ClipMergeCustomSeparator);
            clipMergeCustomSeparator.AccessibleName = "Custom ClipMerge text separator";
            clipMergeCustomSeparator.AccessibleDescription = "Text inserted between merged selections when Custom is selected. Backslash n, backslash r backslash n, and backslash t are supported.";
            Action updateClipMergeAvailability = () =>
            {
                clipMergeWindow.Enabled = clipMergeEnabled.Checked;
                clipMergeSeparator.Enabled = clipMergeEnabled.Checked;
                clipMergeCustomSeparator.Enabled = clipMergeEnabled.Checked && string.Equals(Convert.ToString(clipMergeSeparator.SelectedItem), "Custom", StringComparison.OrdinalIgnoreCase);
            };
            clipMergeEnabled.CheckedChanged += (s, e) => updateClipMergeAvailability();
            clipMergeSeparator.SelectedIndexChanged += (s, e) => updateClipMergeAvailability();
            updateClipMergeAvailability();
            multipleEntrySeparator = NewComboBox(
                "Multiple selected entries separator",
                new[] { "No separator", "New line", "Blank line", "Space", "Comma and space", "Custom" },
                DisplayMultipleEntrySeparator(settings.MultipleEntrySeparatorMode));
            multipleEntryCustomSeparator = NewTextBox(settings.MultipleEntryCustomSeparator);
            multipleEntryCustomSeparator.AccessibleName = "Custom multiple-entry separator";
            multipleEntryCustomSeparator.AccessibleDescription = "Text inserted between selected clipboard entries when Custom is selected. Backslash n, backslash r backslash n, and backslash t are supported.";
            Action updateMultipleEntrySeparatorAvailability = () =>
            {
                multipleEntryCustomSeparator.Enabled = string.Equals(Convert.ToString(multipleEntrySeparator.SelectedItem), "Custom", StringComparison.OrdinalIgnoreCase);
            };
            multipleEntrySeparator.SelectedIndexChanged += (s, e) => updateMultipleEntrySeparatorAvailability();
            updateMultipleEntrySeparatorAvailability();
            autoGroupByApp = NewCheckBox("Automatically group &new clips by source application", settings.AutoGroupByApp);
            autoCopyLatestRemoteText = NewCheckBox("Put new text received or sent to Clipman on the &clipboard", settings.AutoCopyLatestRemoteText);
            autoCopyLatestRemoteText.AccessibleDescription = "When checked, Clipman copies newly created text received from another device or added through Windows Send To and command-line additions onto this device's clipboard. Reusing an older entry on another device does not trigger this. This is off by default.";
            pasteAfterEnter = NewCheckBox("After Enter, paste into the pre&vious application", settings.PasteAfterEnter);
            pasteAfterEnter.AccessibleDescription = "When checked, pressing Enter on a Text or Links history entry copies it, closes Clipman, returns to the previously active application, and pastes it. This is off by default.";
            dynamicHistoryMode = NewCheckBox("Open history to the most recent clipboard t&ype", settings.DynamicHistoryMode);
            dynamicHistoryMode.AccessibleDescription = "When checked, opening history selects Text, Links, or Files according to the most recent clipboard data Clipman accepted during this run. This is off by default.";
            autoRemoveUrlTracking = NewCheckBox("Automatically remove URL &tracking from copied text", settings.AutoRemoveUrlTracking);
            linksHistoryEnabled = NewCheckBox("Show &Links history tab", settings.LinksHistoryEnabled);
            richTextHistoryEnabled = NewCheckBox("Preserve copied formatting and show rich te&xt history", settings.RichTextHistoryEnabled);
            includeImagesInRichText = NewCheckBox("Include copied i&mages in rich text history", settings.IncludeImagesInRichText);
            autoAddImageFilesToRichText = NewCheckBox("Also add copied PNG and JPEG &files to rich text history", settings.AutoAddImageFilesToRichText);
            richTextHistoryEnabled.AccessibleDescription = "When checked, Clipman preserves available HTML and RTF formatting alongside plain text and shows the Rich Text history tab. Enable this before copying formatted content. This is off by default.";
            includeImagesInRichText.AccessibleDescription = "When checked, Clipman can store a bounded PNG or JPEG clipboard image as an optimized Rich Text entry. Images remain inside the history database and count toward its size. Preserved image metadata can include camera or location information and follows the history's encryption and sync choices. This is off by default.";
            autoAddImageFilesToRichText.AccessibleDescription = "When checked, copying exactly one PNG or JPEG file records the normal File History event and also adds the image to Rich Text history. This is off by default. You can still paste one copied image file explicitly while Rich Text history is open.";
            includeImagesInRichText.Enabled = richTextHistoryEnabled.Checked;
            autoAddImageFilesToRichText.Enabled = richTextHistoryEnabled.Checked && includeImagesInRichText.Checked;
            richTextHistoryEnabled.CheckedChanged += (s, e) =>
            {
                includeImagesInRichText.Enabled = richTextHistoryEnabled.Checked;
                if (!richTextHistoryEnabled.Checked)
                {
                    includeImagesInRichText.Checked = false;
                    autoAddImageFilesToRichText.Checked = false;
                }
                autoAddImageFilesToRichText.Enabled = richTextHistoryEnabled.Checked && includeImagesInRichText.Checked;
            };
            includeImagesInRichText.CheckedChanged += (s, e) =>
            {
                autoAddImageFilesToRichText.Enabled = richTextHistoryEnabled.Checked && includeImagesInRichText.Checked;
                if (!includeImagesInRichText.Checked) autoAddImageFilesToRichText.Checked = false;
            };
            linksHistoryEnabled.AccessibleDescription = "When checked, copied HTTP and HTTPS links that are the whole clipboard entry also appear in a separate Links history tab. When unchecked, links remain in Text history.";
            saveListPosition = NewCheckBox("Save list &position", settings.SaveListPosition);
            removeDuplicates = NewCheckBox("&Remove duplicate entries", settings.RemoveDuplicates);
            duplicateMode = NewComboBox("Duplicate handling", new[] { "Move to top", "Ignore", "Keep both" }, DisplayDuplicateMode(settings.DuplicateMode));
            removeDuplicates.Checked = !string.Equals(StoredDuplicateMode(Convert.ToString(duplicateMode.SelectedItem)), "KeepBoth", StringComparison.OrdinalIgnoreCase);
            maxHistoryEntries = NewNumeric(Clamp(settings.MaxHistoryEntries, 0, 100000), 0, 100000, 100);
            maxHistoryDays = NewNumeric(Clamp(settings.MaxHistoryDays, 0, 3650), 0, 3650, 1);

            var generalLayout = NewRows();
            AddFullRow(generalLayout, active);
            AddRow(generalLayout, "Device la&bel:", deviceName);
            AddFullRow(generalLayout, confirmDeletions);
            AddFullRow(generalLayout, confirmWebsiteTitleRequests);
            AddFullRow(generalLayout, autoNameCopiedWebsiteLinks);
            AddFullRow(generalLayout, soundsEnabled);
            AddFullRow(generalLayout, clipMergeEnabled);
            AddRow(generalLayout, "Merge &window, milliseconds:", clipMergeWindow);
            AddRow(generalLayout, "Text separator &kind:", clipMergeSeparator);
            AddRow(generalLayout, "Custom separator se&quence:", clipMergeCustomSeparator);
            AddFullRow(generalLayout, NewNote("ClipMerge accepts 200 to 2000 milliseconds. Merged formatted text becomes plain text. Files merge only when copy or cut operations match."));
            AddRow(generalLayout, "Selected-clips &join:", multipleEntrySeparator);
            AddRow(generalLayout, "Custom join string:", multipleEntryCustomSeparator);
            AddFullRow(generalLayout, NewNote("This separator is inserted when copying or pasting more than one selected Text, Links, or Rich Text entry. Custom separators accept \\n, \\r\\n, \\r, and \\t."));
            AddFullRow(generalLayout, autoGroupByApp);
            AddFullRow(generalLayout, autoCopyLatestRemoteText);
            AddFullRow(generalLayout, pasteAfterEnter);
            AddFullRow(generalLayout, dynamicHistoryMode);
            AddFullRow(generalLayout, autoRemoveUrlTracking);
            AddFullRow(generalLayout, linksHistoryEnabled);
            AddFullRow(generalLayout, richTextHistoryEnabled);
            AddFullRow(generalLayout, includeImagesInRichText);
            AddFullRow(generalLayout, autoAddImageFilesToRichText);
            AddFullRow(generalLayout, saveListPosition);
            AddFullRow(generalLayout, removeDuplicates);
            AddRow(generalLayout, "&Duplicate handling:", duplicateMode);
            AddRow(generalLayout, "Maximum &entries:", maxHistoryEntries);
            AddRow(generalLayout, "Maximum entry a&ge, days:", maxHistoryDays);
            AddFullRow(generalLayout, NewNote("Use 0 for no limit. Pinned entries are kept."));
            general.Controls.Add(generalLayout);

            autoRemoveUnavailableFileHistoryEvents = NewCheckBox("Automatically remove &unavailable file-history events", settings.AutoRemoveUnavailableFileHistoryEvents);
            diagnosticsFileHistoryLimit = NewNumeric(Clamp(settings.DiagnosticsFileHistoryLimit, 0, 200), 0, 200, 1);
            var fileHistoryLayout = NewRows();
            AddFullRow(fileHistoryLayout, autoRemoveUnavailableFileHistoryEvents);
            AddFullRow(fileHistoryLayout, NewNote("Unavailable events include non-file clipboard events that cannot be restored as files, and file events where all referenced paths are now missing."));
            AddRow(fileHistoryLayout, "&Diagnostics event limit:", diagnosticsFileHistoryLimit);
            AddFullRow(fileHistoryLayout, NewNote("Use 0 to include no file-history event details in diagnostics. The total event count is still shown."));
            fileHistory.Controls.Add(fileHistoryLayout);

            showHotkey = NewHotkeyBox(settings.ShowHistoryHotkey, "Show or hide clipboard history global hotkey");
            toggleHotkey = NewHotkeyBox(settings.ToggleActiveHotkey, "Toggle clipboard monitoring global hotkey");
            saveCurrentClipboardHotkey = NewHotkeyBox(settings.SaveCurrentClipboardHotkey, "Save current clipboard to history global hotkey, optional");
            quickClipHotkey = NewHotkeyBox(settings.QuickClipHotkey, "Quick Clip global hotkey, optional");
            quickClipHotkey.AccessibleDescription = "Show or hide one unfinished Quick Clip. Hiding keeps the draft until it is saved, cancelled, or Clipman quits. " + quickClipHotkey.AccessibleDescription;
            confirmSingleModifierHotkeys = NewCheckBox("&Warn before saving single-modifier global hotkeys", settings.ConfirmSingleModifierHotkeys);
            confirmSingleModifierHotkeys.AccessibleDescription = "When checked, Clipman warns before saving an allowed global hotkey that uses only one modifier. You can also turn this warning off from its confirmation dialog.";
            var hotkeyLayout = NewRows();
            AddRow(hotkeyLayout, "&Show history hotkey:", showHotkey);
            AddRow(hotkeyLayout, "&Toggle on/off hotkey:", toggleHotkey);
            AddRow(hotkeyLayout, "Save current &clipboard hotkey:", saveCurrentClipboardHotkey);
            AddRow(hotkeyLayout, "&Quick Clip hotkey:", quickClipHotkey);
            AddFullRow(hotkeyLayout, confirmSingleModifierHotkeys);
            AddFullRow(hotkeyLayout, NewNote("The Save Current Clipboard hotkey is optional and works as a deliberate one-shot save even when clipboard monitoring is off."));
            AddFullRow(hotkeyLayout, NewNote("Most global hotkeys should use at least two modifiers. For compatibility, one modifier is allowed with function keys, Grave, or Backslash. Single-modifier letters, numbers, comma, and ordinary editing keys are rejected."));
            hotkeys.Controls.Add(hotkeyLayout);

            databasePath = NewTextBox(DisplayDatabaseFolder(settings.DatabasePath));
            storageMode = NewComboBox("History storage type", new[] { "Local or shared folder", "Clipman Server" }, DisplayStorageMode(settings.StorageMode));
            serverUrl = NewTextBox(settings.ServerUrl);
            serverUrl.AccessibleName = "Clipman Server host";
            serverToken = NewTextBox(settings.ServerToken);
            serverToken.UseSystemPasswordChar = true;
            serverToken.AccessibleName = "Clipman Server token";
            serverToken.AccessibleDescription = "Server authentication token. The token is hidden on screen and saved with Windows user protection.";
            serverCaStatus = NewNote(string.Empty);
            serverCaStatus.AccessibleName = "Private certificate authority status";
            serverCaFingerprint = NewTextBox(string.Empty);
            serverCaFingerprint.ReadOnly = true;
            serverCaFingerprint.AccessibleName = "Private certificate authority SHA-256 fingerprint";
            databasePassword = new TextBox
            {
                Width = 260,
                UseSystemPasswordChar = true,
                AccessibleName = "History database password",
                AccessibleDescription = "Password used to encrypt the shared Clipman history database. Leave blank to keep the current password."
            };
            databasePasswordConfirm = new TextBox
            {
                Width = 260,
                UseSystemPasswordChar = true,
                AccessibleName = "Confirm history database password",
                AccessibleDescription = "Retype the history database password. The password and confirmation must match before Clipman saves it."
            };
            showDatabasePassword = NewCheckBox("Sho&w history password", false);
            rememberDatabasePassword = NewCheckBox("&Remember history password on this computer", settings.RememberDatabasePassword);
            rememberDatabasePassword.AccessibleDescription = "When checked, Clipman stores the history password with Windows user protection. When unchecked, Clipman asks for the password when it starts and keeps it only for the current session.";
            ignoredProcesses = new TextBox
            {
                Width = 455,
                Height = 115,
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                Text = string.Join(Environment.NewLine, settings.IgnoredProcesses ?? new List<string>()),
                AccessibleName = "Ignored applications"
            };
            ignoredProcesses.Leave += (s, e) => ApplyNow();
            databasePath.Leave += (s, e) => ApplyNow();
            var browse = new Button { Text = "&Browse...", Width = 90 };
            browse.Click += (s, e) => BrowseDatabase();
            var generatePassword = new Button { Text = "&Generate password", Width = 130 };
            generatePassword.Click += (s, e) => GenerateDatabasePassword();
            var clearPassword = new Button { Text = "Use &no password", Width = 130 };
            clearPassword.Click += (s, e) => UseNoDatabasePassword();
            var addRunningApp = new Button { Text = "Add runn&ing app...", Width = 125 };
            addRunningApp.Click += (s, e) => AddRunningApplication();
            var importServerConnection = new Button { Text = "Import server &file...", AutoSize = true };
            importServerConnection.AccessibleDescription = "Import a Clipman Server connection file, review its address, and apply it to these preferences.";
            importServerConnection.Click += (s, e) => ImportServerConnection();
            var exportServerConnection = new Button { Text = "E&xport server file...", AutoSize = true };
            exportServerConnection.AccessibleDescription = "Export the current Clipman Server address and private token to a connection file.";
            exportServerConnection.Click += (s, e) => ExportServerConnection();
            var importServerAuthority = new Button { Text = "Import a&uthority...", AutoSize = true };
            importServerAuthority.AccessibleDescription = "Import a public private-authority certificate for the currently entered HTTPS server host.";
            importServerAuthority.Click += (s, e) => ImportServerAuthority();
            var removeServerAuthority = new Button { Text = "Remo&ve authority", AutoSize = true };
            removeServerAuthority.AccessibleDescription = "Remove the app-specific private certificate authority without changing the server address or token.";
            var syncRulesButton = new Button { Text = "S&ync rules...", AutoSize = true };
            syncRulesButton.AccessibleName = "Sync rules";
            syncRulesButton.AccessibleDescription = "Opens the sync rules editor, which partitions clipboard history into named channels and controls which devices receive each channel.";
            syncRulesButton.Click += (s, e) => OpenSyncRulesEditor();
            removeServerAuthority.Click += (s, e) => RemoveServerAuthority();

            var dbPanel = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
            dbPanel.Controls.Add(databasePath);
            dbPanel.Controls.Add(browse);
            var passwordPanel = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
            passwordPanel.Controls.Add(databasePassword);
            var passwordConfirmPanel = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
            passwordConfirmPanel.Controls.Add(databasePasswordConfirm);
            passwordConfirmPanel.Controls.Add(showDatabasePassword);
            var passwordActionsPanel = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
            passwordActionsPanel.Controls.Add(generatePassword);
            passwordActionsPanel.Controls.Add(clearPassword);
            var ignoredPanel = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
            ignoredPanel.Controls.Add(ignoredProcesses);
            ignoredPanel.Controls.Add(addRunningApp);

            var storageLayout = NewRows();
            AddRow(storageLayout, "Storage &type:", storageMode);
            AddRow(storageLayout, "&Data folder:", dbPanel);
            AddFullRow(storageLayout, NewNote("Choose the folder that contains Clipman's settings, sounds, logs, file history, and local text-history cache. In server mode, Clipman syncs that text-history cache with a Clipman Server."));
            AddRow(storageLayout, "Server &host:", serverUrl);
            AddRow(storageLayout, "Server t&oken:", serverToken);
            var serverFilePanel = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
            serverFilePanel.Controls.Add(importServerConnection);
            serverFilePanel.Controls.Add(exportServerConnection);
            serverFilePanel.Controls.Add(importServerAuthority);
            serverFilePanel.Controls.Add(removeServerAuthority);
            AddFullRow(storageLayout, serverFilePanel);
            AddFullRow(storageLayout, serverCaStatus);
            AddRow(storageLayout, "Authority fingerprint chec&ksum:", serverCaFingerprint);
            AddFullRow(storageLayout, NewNote("Enter a host and port such as home-server:49152. Clipman will infer the local server protocol. Server mode stores the raw clipman-history.clipdb on a Clipman Server. The server never knows the history password; encryption still happens on this computer."));
            AddFullRow(storageLayout, syncRulesButton);
            AddFullRow(storageLayout, NewNote("Sync rules split clipboard history into named channels so only chosen devices receive each channel. This is off by default and independent of the storage type above."));
            AddRow(storageLayout, "History &password:", passwordPanel);
            AddRow(storageLayout, "&Confirm password:", passwordConfirmPanel);
            AddFullRow(storageLayout, rememberDatabasePassword);
            AddFullRow(storageLayout, passwordActionsPanel);
            AddFullRow(storageLayout, NewNote("Leave the password fields blank to keep the current password. To change or add encryption, type the same password in both fields. When Remember is unchecked, Clipman does not save an unlockable password in settings and will ask for it when it starts. To remove encryption, choose Use no password."));
            AddRow(storageLayout, "Ignored &applications:", ignoredPanel);
            AddFullRow(storageLayout, NewNote("One process name per line, such as keepass, chrome, or passwordmanager.exe."));
            storage.Controls.Add(storageLayout);
            UpdateServerAuthorityStatus();

            runAtStartup = NewCheckBox("Run Clipman at Windows &startup", settings.RunAtStartup);
            captureClipboardOnStartup = NewCheckBox("Add current &clipboard item to Clipman on start", settings.CaptureClipboardOnStartup);
            captureClipboardOnStartup.AccessibleDescription = "When checked, Clipman tries to add the current Windows clipboard item to history once when Clipman starts. This is off by default and still follows monitoring, ignored application, privacy signal, and sensitive data settings.";
            updateCheckFrequency = NewComboBox("Update check frequency", new[] { "Never", "At startup", "Hourly", "Daily" }, DisplayUpdateFrequency(settings.UpdateCheckFrequency));
            installUpdatesSilently = NewCheckBox("&Install updates silently when possible", settings.InstallUpdatesSilently);
            sendToEnabled = NewCheckBox("Add Clipman to the Windows Send &To menu for text files", settings.SendToEnabled);
            showHistoryAfterSendTo = NewCheckBox("Show history window &after Send To imports", settings.ShowHistoryAfterSendTo);

            var integrationLayout = NewRows();
            AddFullRow(integrationLayout, runAtStartup);
            AddFullRow(integrationLayout, captureClipboardOnStartup);
            AddRow(integrationLayout, "Check for &updates:", updateCheckFrequency);
            AddFullRow(integrationLayout, installUpdatesSilently);
            AddFullRow(integrationLayout, NewNote("Silent installs only run when a GitHub release contains a Clipman ZIP package. Settings are preserved."));
            AddFullRow(integrationLayout, sendToEnabled);
            AddFullRow(integrationLayout, showHistoryAfterSendTo);
            integration.Controls.Add(integrationLayout);

            sensitiveDataMode = NewComboBox("Sensitive data mode", new[] { "Off", "Exclude from history" }, DisplaySensitiveDataMode(settings.SensitiveDataMode));
            sensitiveDataPresets = new CheckedListBox
            {
                Width = 455,
                Height = 145,
                CheckOnClick = true,
                AccessibleName = "Sensitive data exclusion presets",
                AccessibleDescription = "Checked presets are excluded from automatic clipboard history when sensitive data mode is set to Exclude from history."
            };
            var enabledSensitivePresets = new HashSet<string>(settings.SensitiveDataPresetIds ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            foreach (var preset in SensitiveDataExclusion.BuiltInPresets)
            {
                sensitiveDataPresets.Items.Add(preset, enabledSensitivePresets.Contains(preset.Id));
            }
            var sensitiveLayout = NewRows();
            AddRow(sensitiveLayout, "&Sensitive data mode:", sensitiveDataMode);
            AddRow(sensitiveLayout, "Exclusion &presets:", sensitiveDataPresets);
            AddFullRow(sensitiveLayout, NewNote("Sensitive data exclusions apply only to automatic clipboard capture. They do not change the Windows clipboard, existing history, Send To imports, explicit imports, or entries you manually copy from Clipman."));
            AddFullRow(sensitiveLayout, NewNote("Built-in presets are deliberately off by default. Credit card detection uses a Luhn check to reduce false positives. International phone numbers include compact E.164-style numbers such as +447890123456 and common spaced, dashed, dotted, or bracketed variants."));
            sensitiveData.Controls.Add(sensitiveLayout);

            preferencesTabs.TabPages.Add(general);
            preferencesTabs.TabPages.Add(fileHistory);
            preferencesTabs.TabPages.Add(hotkeys);
            preferencesTabs.TabPages.Add(storage);
            preferencesTabs.TabPages.Add(integration);
            preferencesTabs.TabPages.Add(sensitiveData);
            preferencesTabs.SelectedIndex = Clamp(settings.LastPreferencesTab, 0, preferencesTabs.TabPages.Count - 1);
            preferencesTabs.SelectedIndexChanged += (s, e) => ApplyNow();
            Controls.Add(preferencesTabs);

            closeButton = new ShortcutButton
            {
                Text = "Close",
                ShortcutText = "Esc",
                ShortcutKeys = Keys.Escape,
                Left = 690,
                Top = 535,
                Width = 80,
                Anchor = AnchorStyles.Right | AnchorStyles.Bottom,
                AccessibleName = "Close",
                AccessibleDescription = "Closes Preferences. Shortcut Escape."
            };
            closeButton.Click += (s, e) => Close();
            Controls.Add(closeButton);
            AcceptButton = closeButton;
            CancelButton = closeButton;

            WireLiveEvents();
            loading = false;
            ContextHelp.Prepare(this, true);
        }

        public void SetActiveChecked(bool value)
        {
            if (active == null) return;
            loading = true;
            try
            {
                active.Checked = value;
                settings.Active = value;
            }
            finally
            {
                loading = false;
            }
        }

        private void WireLiveEvents()
        {
            showHotkey.TextChanged += (s, e) => ApplyNow();
            toggleHotkey.TextChanged += (s, e) => ApplyNow();
            saveCurrentClipboardHotkey.TextChanged += (s, e) => ApplyNow();
            quickClipHotkey.TextChanged += (s, e) => ApplyNow();
            removeDuplicates.CheckedChanged += (s, e) =>
            {
                if (!loading)
                {
                    duplicateMode.SelectedItem = removeDuplicates.Checked ? "Move to top" : "Keep both";
                }
                ApplyNow();
            };
            duplicateMode.SelectedIndexChanged += (s, e) =>
            {
                if (!loading)
                {
                    var storedDuplicateMode = StoredDuplicateMode(Convert.ToString(duplicateMode.SelectedItem));
                    if (removeDuplicates.Checked == string.Equals(storedDuplicateMode, "KeepBoth", StringComparison.OrdinalIgnoreCase))
                    {
                        loading = true;
                        try
                        {
                            removeDuplicates.Checked = !string.Equals(storedDuplicateMode, "KeepBoth", StringComparison.OrdinalIgnoreCase);
                        }
                        finally
                        {
                            loading = false;
                        }
                    }
                }
                ApplyNow();
            };
            soundsEnabled.CheckedChanged += (s, e) => ApplyNow();
            clipMergeEnabled.CheckedChanged += (s, e) => ApplyNow();
            clipMergeWindow.ValueChanged += (s, e) => ApplyNow();
            clipMergeSeparator.SelectedIndexChanged += (s, e) => ApplyNow();
            clipMergeCustomSeparator.TextChanged += (s, e) => ApplyNow();
            multipleEntrySeparator.SelectedIndexChanged += (s, e) => ApplyNow();
            multipleEntryCustomSeparator.TextChanged += (s, e) => ApplyNow();
            autoGroupByApp.CheckedChanged += (s, e) => ApplyNow();
            autoCopyLatestRemoteText.CheckedChanged += (s, e) => ApplyNow();
            pasteAfterEnter.CheckedChanged += (s, e) => ApplyNow();
            dynamicHistoryMode.CheckedChanged += (s, e) => ApplyNow();
            autoRemoveUrlTracking.CheckedChanged += (s, e) => ApplyNow();
            linksHistoryEnabled.CheckedChanged += (s, e) => ApplyNow();
            saveListPosition.CheckedChanged += (s, e) => ApplyNow();
            active.CheckedChanged += (s, e) => ApplyNow();
            deviceName.Leave += (s, e) => ApplyNow();
            confirmDeletions.CheckedChanged += (s, e) => ApplyNow();
            confirmWebsiteTitleRequests.CheckedChanged += (s, e) => ApplyNow();
            autoNameCopiedWebsiteLinks.CheckedChanged += (s, e) => ApplyNow();
            autoRemoveUnavailableFileHistoryEvents.CheckedChanged += (s, e) => ApplyNow();
            diagnosticsFileHistoryLimit.ValueChanged += (s, e) => ApplyNow();
            runAtStartup.CheckedChanged += (s, e) => ApplyNow();
            captureClipboardOnStartup.CheckedChanged += (s, e) => ApplyNow();
            updateCheckFrequency.SelectedIndexChanged += (s, e) => ApplyNow();
            installUpdatesSilently.CheckedChanged += (s, e) => ApplyNow();
            maxHistoryEntries.ValueChanged += (s, e) => ApplyNow();
            maxHistoryDays.ValueChanged += (s, e) => ApplyNow();
            showDatabasePassword.CheckedChanged += (s, e) => ToggleDatabasePasswordVisibility();
            sendToEnabled.CheckedChanged += (s, e) => ApplyNow();
            showHistoryAfterSendTo.CheckedChanged += (s, e) => ApplyNow();
            sensitiveDataMode.SelectedIndexChanged += (s, e) => ApplyNow();
            sensitiveDataPresets.ItemCheck += (s, e) => BeginInvoke(new Action(ApplyNow));
        }

        private async void ApplyNow()
        {
            if (loading) return;
            if (applying)
            {
                applyAgain = true;
                return;
            }

            HotkeyDefinition parsed;
            if (!HotkeyDefinition.TryParse(showHotkey.Text, out parsed) ||
                !HotkeyDefinition.TryParse(toggleHotkey.Text, out parsed) ||
                (!string.IsNullOrWhiteSpace(saveCurrentClipboardHotkey.Text) && !HotkeyDefinition.TryParse(saveCurrentClipboardHotkey.Text, out parsed)) ||
                (!string.IsNullOrWhiteSpace(quickClipHotkey.Text) && !HotkeyDefinition.TryParse(quickClipHotkey.Text, out parsed)) ||
                HotkeysConflict(showHotkey.Text, toggleHotkey.Text, saveCurrentClipboardHotkey.Text, quickClipHotkey.Text) ||
                ConflictsWithQuickPasteHotkey(saveCurrentClipboardHotkey.Text) ||
                ConflictsWithQuickPasteHotkey(quickClipHotkey.Text) ||
                string.IsNullOrWhiteSpace(databasePath.Text))
            {
                return;
            }

            if (!ValidateDatabasePasswordInput(false)) return;
            var resolvedDatabasePath = DatabasePathFromFolderOrFile(databasePath.Text);
            if (string.IsNullOrEmpty(resolvedDatabasePath)) return;

            settings.ShowHistoryHotkey = showHotkey.Text.Trim();
            settings.ToggleActiveHotkey = toggleHotkey.Text.Trim();
            settings.SaveCurrentClipboardHotkey = saveCurrentClipboardHotkey.Text.Trim();
            settings.QuickClipHotkey = quickClipHotkey.Text.Trim();
            settings.DuplicateMode = StoredDuplicateMode(Convert.ToString(duplicateMode.SelectedItem));
            settings.RemoveDuplicates = !string.Equals(settings.DuplicateMode, "KeepBoth", StringComparison.OrdinalIgnoreCase);
            settings.SoundsEnabled = soundsEnabled.Checked;
            settings.ClipMergeEnabled = clipMergeEnabled.Checked;
            settings.ClipMergeWindowMilliseconds = Convert.ToInt32(clipMergeWindow.Value);
            settings.ClipMergeSeparatorMode = StoredClipMergeSeparator(Convert.ToString(clipMergeSeparator.SelectedItem));
            settings.ClipMergeCustomSeparator = clipMergeCustomSeparator.Text ?? string.Empty;
            settings.MultipleEntrySeparatorMode = StoredMultipleEntrySeparator(Convert.ToString(multipleEntrySeparator.SelectedItem));
            settings.MultipleEntryCustomSeparator = multipleEntryCustomSeparator.Text ?? string.Empty;
            settings.AutoGroupByApp = autoGroupByApp.Checked;
            settings.AutoCopyLatestRemoteText = autoCopyLatestRemoteText.Checked;
            settings.PasteAfterEnter = pasteAfterEnter.Checked;
            settings.DynamicHistoryMode = dynamicHistoryMode.Checked;
            settings.AutoRemoveUrlTracking = autoRemoveUrlTracking.Checked;
            settings.LinksHistoryEnabled = linksHistoryEnabled.Checked;
            settings.RichTextHistoryEnabled = richTextHistoryEnabled.Checked;
            settings.IncludeImagesInRichText = richTextHistoryEnabled.Checked && includeImagesInRichText.Checked;
            settings.AutoAddImageFilesToRichText = settings.IncludeImagesInRichText && autoAddImageFilesToRichText.Checked;
            settings.LastSelectedHistoryTab = HistoryTabs.Normalize(settings.LastSelectedHistoryTab, settings.LinksHistoryEnabled, settings.RichTextHistoryEnabled);
            settings.SaveListPosition = saveListPosition.Checked;
            settings.Active = active.Checked;
            settings.DeviceName = string.IsNullOrWhiteSpace(deviceName.Text) ? Environment.MachineName : deviceName.Text.Trim();
            settings.ConfirmDeletions = confirmDeletions.Checked;
            settings.ConfirmSingleModifierHotkeys = confirmSingleModifierHotkeys.Checked;
            settings.ConfirmWebsiteTitleRequests = confirmWebsiteTitleRequests.Checked;
            settings.AutoNameCopiedWebsiteLinks = autoNameCopiedWebsiteLinks.Checked;
            settings.AutoRemoveUnavailableFileHistoryEvents = autoRemoveUnavailableFileHistoryEvents.Checked;
            settings.DiagnosticsFileHistoryLimit = (int)diagnosticsFileHistoryLimit.Value;
            settings.RunAtStartup = runAtStartup.Checked;
            settings.CaptureClipboardOnStartup = captureClipboardOnStartup.Checked;
            settings.UpdateCheckFrequency = StoredUpdateFrequency(Convert.ToString(updateCheckFrequency.SelectedItem));
            settings.InstallUpdatesSilently = installUpdatesSilently.Checked;
            settings.LastPreferencesTab = preferencesTabs == null ? 0 : preferencesTabs.SelectedIndex;
            settings.RememberDatabasePassword = rememberDatabasePassword.Checked;
            settings.PlainDatabasePassword = string.Empty;
            settings.PasswordClearRequested = passwordClearRequested;
            if (databasePassword.Text.Length > 0)
            {
                settings.PasswordClearRequested = false;
                settings.PlainDatabasePassword = databasePassword.Text;
                settings.ProtectedDatabasePassword = settings.RememberDatabasePassword ? DatabasePasswordProtector.Protect(databasePassword.Text) : string.Empty;
                settings.DatabaseEncryptionEnabled = true;
            }
            else
            {
                if (!settings.RememberDatabasePassword)
                {
                    settings.ProtectedDatabasePassword = string.Empty;
                }
                settings.DatabaseEncryptionEnabled = settings.DatabaseEncryptionEnabled || !string.IsNullOrWhiteSpace(settings.ProtectedDatabasePassword);
            }
            settings.DatabasePath = resolvedDatabasePath;
            settings.UseDefaultDatabasePath = IsCurrentDefaultDatabasePath(settings.DatabasePath);
            settings.StorageMode = StoredStorageMode(Convert.ToString(storageMode.SelectedItem));
            settings.ServerUrl = ServerSettingsSanitizer.CleanUrl(serverUrl.Text);
            settings.ServerToken = ServerSettingsSanitizer.CleanToken(serverToken.Text);
            NormalizePendingServerAuthority(!loading);
            if (!loading)
            {
                UpdateTextIfChanged(serverUrl, settings.ServerUrl);
                UpdateTextIfChanged(serverToken, settings.ServerToken);
            }
            settings.MaxHistoryEntries = (int)maxHistoryEntries.Value;
            settings.MaxHistoryDays = (int)maxHistoryDays.Value;
            settings.SendToEnabled = sendToEnabled.Checked;
            settings.ShowHistoryAfterSendTo = showHistoryAfterSendTo.Checked;
            settings.SensitiveDataMode = StoredSensitiveDataMode(Convert.ToString(sensitiveDataMode.SelectedItem));
            settings.SensitiveDataPresetIds = sensitiveDataPresets.CheckedItems
                .OfType<SensitiveDataPreset>()
                .Select(p => p.Id)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            settings.IgnoredProcesses = ignoredProcesses.Lines
                .Select(l => l.Trim())
                .Where(l => l.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (applySettings != null)
            {
                var focused = ActiveControl;
                var snapshot = CloneSettings(settings);
                snapshot.PlainDatabasePassword = settings.PlainDatabasePassword;
                snapshot.PasswordClearRequested = settings.PasswordClearRequested;
                applying = true;
                try
                {
                    await applySettings(snapshot);
                }
                catch (Exception ex)
                {
                    closeAfterApply = false;
                    applyAgain = false;
                    if (!IsDisposed)
                        MessageBox.Show(this, "Clipman could not finish applying these preferences.\r\n\r\n" + ex.Message,
                            "Clipman Preferences", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                finally
                {
                    applying = false;
                }
                if (IsDisposed) return;
                if (!applyAgain)
                {
                    passwordClearRequested = false;
                    settings.PasswordClearRequested = false;
                    settings.ProtectedDatabasePassword = snapshot.ProtectedDatabasePassword;
                }
                BeginInvoke(new Action(() =>
                {
                    if (IsDisposed) return;
                    if (applyAgain)
                    {
                        applyAgain = false;
                        ApplyNow();
                        return;
                    }
                    if (closeAfterApply)
                    {
                        readyToClose = true;
                        Close();
                        return;
                    }
                    if (focused != null && !focused.IsDisposed)
                    {
                        if (ContainsFocus && ActiveControl == focused) focused.Focus();
                    }
                }));
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                Close();
                e.Handled = true;
                return;
            }

            base.OnKeyDown(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if ((keyData & Keys.Control) == Keys.Control &&
                (keyData & Keys.Alt) == 0 &&
                (keyData & Keys.Shift) == 0 &&
                SelectPreferencesTabByShortcut(keyData & Keys.KeyCode))
            {
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private bool SelectPreferencesTabByShortcut(Keys key)
        {
            if (preferencesTabs == null) return false;

            var index = -1;
            if (key >= Keys.D1 && key <= Keys.D9)
            {
                index = key - Keys.D1;
            }
            else if (key == Keys.D0)
            {
                index = 9;
            }
            else if (key >= Keys.NumPad1 && key <= Keys.NumPad9)
            {
                index = key - Keys.NumPad1;
            }
            else if (key == Keys.NumPad0)
            {
                index = 9;
            }

            if (index < 0 || index >= preferencesTabs.TabPages.Count) return false;
            preferencesTabs.SelectedIndex = index;
            return true;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (readyToClose || e.CloseReason != CloseReason.UserClosing)
            {
                base.OnFormClosing(e);
                return;
            }
            if (!string.IsNullOrWhiteSpace(databasePath.Text) && string.IsNullOrEmpty(DatabasePathFromFolderOrFile(databasePath.Text)))
            {
                MessageBox.Show(this, "Enter a valid Clipman data folder, or use Browse to select it.",
                    "Clipman Preferences", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                databasePath.Focus();
                e.Cancel = true;
                return;
            }

            if (!ValidateDatabasePasswordInput(true))
            {
                e.Cancel = true;
                return;
            }

            if (!ConfirmSingleModifierHotkeys())
            {
                e.Cancel = true;
                return;
            }

            ApplyNow();
            if (applying)
            {
                closeAfterApply = true;
                e.Cancel = true;
                return;
            }
            base.OnFormClosing(e);
        }

        private void OpenSyncRulesEditor()
        {
            if (openSyncRules == null) return;
            var applied = openSyncRules();
            if (applied)
            {
                MessageBox.Show(this, "Sync rules were updated.", "Clipman Sync Rules", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void ImportServerConnection()
        {
            using (var dialog = new OpenFileDialog
            {
                Title = "Import Clipman Server connection",
                Filter = "Clipman Server connection (*.clpconf)|*.clpconf|All files (*.*)|*.*",
                CheckFileExists = true,
                Multiselect = false
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;

                if (new FileInfo(dialog.FileName).Length > 65536)
                {
                    MessageBox.Show(this, "This connection file is too large.", "Clipman Server connection", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                ServerConnectionDetails details;
                string error;
                if (!ServerSettingsSanitizer.TryParseConnectionConfig(File.ReadAllText(dialog.FileName), out details, out error))
                {
                    MessageBox.Show(this, error, "Clipman Server connection", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                var result = MessageBox.Show(
                    this,
                    "Import this Clipman Server connection?\r\n\r\n" + details.Address +
                    ConnectionAuthoritySummary(details.Authority) +
                    "\r\n\r\nThe token will remain hidden in preferences. Clipman Server requires a unique history password. Synchronization will not start until the connection is applied with a password.",
                    "Clipman Server connection",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (result != DialogResult.Yes) return;

                storageMode.SelectedItem = "Clipman Server";
                serverUrl.Text = details.Address;
                serverToken.Text = details.Token;
                if (details.Authority != null)
                {
                    settings.ServerCaCertPem = details.Authority.Pem;
                    settings.ServerCaHost = details.Authority.Host;
                }
                else
                {
                    ServerCertificateAuthority existing;
                    string existingError;
                    if (!ServerSettingsSanitizer.TryParseCertificateAuthority(
                        settings.ServerCaCertPem,
                        details.Address,
                        out existing,
                        out existingError) ||
                        (existing != null && !string.Equals(existing.Host, settings.ServerCaHost, StringComparison.OrdinalIgnoreCase)))
                    {
                        settings.ServerCaCertPem = string.Empty;
                        settings.ServerCaHost = string.Empty;
                    }
                }
                UpdateServerAuthorityStatus();
                if (HasEffectiveDatabasePassword())
                {
                    serverUrl.Focus();
                }
                else
                {
                    databasePassword.Focus();
                }
            }
        }

        private void ExportServerConnection()
        {
            string json;
            string error;
            if (!ServerSettingsSanitizer.TryCreateConnectionConfig(
                serverUrl.Text,
                serverToken.Text,
                settings.ServerCaCertPem,
                settings.ServerCaHost,
                out json,
                out error))
            {
                MessageBox.Show(this, error, "Clipman Server connection", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var confirm = MessageBox.Show(
                this,
                "This file contains the private Clipman Server token. Anyone with the file can connect to that server. Save it only somewhere you trust, then delete it or move it to a password manager after configuring your devices.\r\n\r\nExport the connection file?",
                "Export Clipman Server connection",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (confirm != DialogResult.Yes) return;

            using (var dialog = new SaveFileDialog
            {
                Title = "Export Clipman Server connection",
                Filter = "Clipman Server connection (*.clpconf)|*.clpconf",
                FileName = "clipman-server-connection.clpconf",
                AddExtension = true,
                DefaultExt = "clpconf",
                OverwritePrompt = true
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                File.WriteAllText(dialog.FileName, json, new System.Text.UTF8Encoding(false));
                MessageBox.Show(this, "The Clipman Server connection file was exported.", "Clipman Server connection", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void ImportServerAuthority()
        {
            using (var dialog = new OpenFileDialog
            {
                Title = "Import private certificate authority",
                Filter = "Certificate files (*.crt;*.pem;*.cer)|*.crt;*.pem;*.cer|All files (*.*)|*.*",
                CheckFileExists = true,
                Multiselect = false
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                if (new FileInfo(dialog.FileName).Length > 32 * 1024)
                {
                    MessageBox.Show(this, "This certificate authority file is too large.", "Private certificate authority", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                ServerCertificateAuthority authority;
                string error;
                if (!ServerSettingsSanitizer.TryParseCertificateAuthority(
                    File.ReadAllText(dialog.FileName),
                    serverUrl.Text,
                    out authority,
                    out error) || authority == null)
                {
                    MessageBox.Show(this, error.Length == 0 ? "This file does not contain a certificate authority." : error, "Private certificate authority", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                var result = MessageBox.Show(
                    this,
                    "Import private authority for this server?\r\n\r\n" +
                    "Host: " + authority.Host + "\r\n" +
                    "Subject: " + authority.Subject + "\r\n" +
                    "Expires: " + authority.Expires.ToString("D") + "\r\n" +
                    "SHA-256 fingerprint: " + authority.Fingerprint +
                    "\r\n\r\nClipman will trust this authority only for the displayed server host.",
                    "Import private authority for this server?",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2);
                if (result != DialogResult.Yes) return;
                settings.ServerCaCertPem = authority.Pem;
                settings.ServerCaHost = authority.Host;
                UpdateServerAuthorityStatus();
            }
        }

        private void RemoveServerAuthority()
        {
            if (string.IsNullOrWhiteSpace(settings.ServerCaCertPem)) return;
            var result = MessageBox.Show(
                this,
                "Remove the private certificate authority?\r\n\r\nA private-CA server will stop synchronizing unless its authority is trusted by Windows or a new CA-bearing connection file is imported.",
                "Remove private certificate authority?",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (result != DialogResult.Yes) return;
            settings.ServerCaCertPem = string.Empty;
            settings.ServerCaHost = string.Empty;
            UpdateServerAuthorityStatus();
        }

        private void NormalizePendingServerAuthority(bool notify)
        {
            if (string.IsNullOrWhiteSpace(settings.ServerCaCertPem))
            {
                settings.ServerCaHost = string.Empty;
                UpdateServerAuthorityStatus();
                return;
            }
            ServerCertificateAuthority authority;
            string error;
            if (!ServerSettingsSanitizer.TryParseCertificateAuthority(
                settings.ServerCaCertPem,
                settings.ServerUrl,
                out authority,
                out error) ||
                authority == null ||
                (!string.IsNullOrWhiteSpace(settings.ServerCaHost) &&
                 !string.Equals(settings.ServerCaHost, authority.Host, StringComparison.OrdinalIgnoreCase)))
            {
                settings.ServerCaCertPem = string.Empty;
                settings.ServerCaHost = string.Empty;
                if (notify)
                {
                    MessageBox.Show(
                        this,
                        "The private certificate authority was removed because the server host or connection scheme changed. Import the correct authority for the new HTTPS server if it uses a private certificate.",
                        "Private certificate authority removed",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
            }
            else
            {
                settings.ServerCaCertPem = authority.Pem;
                settings.ServerCaHost = authority.Host;
            }
            UpdateServerAuthorityStatus();
        }

        private void UpdateServerAuthorityStatus()
        {
            ServerCertificateAuthority authority;
            string error;
            if (string.IsNullOrWhiteSpace(settings.ServerCaCertPem))
            {
                serverCaStatus.Text = "Private certificate authority: Not configured";
                serverCaFingerprint.Text = string.Empty;
                return;
            }
            if (!ServerSettingsSanitizer.TryParseCertificateAuthority(
                settings.ServerCaCertPem,
                serverUrl.Text,
                out authority,
                out error) || authority == null)
            {
                serverCaStatus.Text = "Private certificate authority: " + error;
                serverCaFingerprint.Text = string.Empty;
                return;
            }
            var expiresSoon = authority.Expires <= DateTime.Now.AddDays(30);
            serverCaStatus.Text = "Private certificate authority: " +
                (expiresSoon ? "Expires soon" : "Configured for " + authority.Host) +
                "; Subject: " + authority.Subject +
                "; Authority expires: " + authority.Expires.ToString("D");
            serverCaFingerprint.Text = authority.Fingerprint;
        }

        private static string ConnectionAuthoritySummary(ServerCertificateAuthority authority)
        {
            if (authority == null) return string.Empty;
            return "\r\n\r\nThis file configures a private certificate authority only for " + authority.Host + "." +
                "\r\nSubject: " + authority.Subject +
                "\r\nAuthority expires: " + authority.Expires.ToString("D") +
                "\r\nSHA-256 fingerprint: " + authority.Fingerprint;
        }

        private bool ConfirmSingleModifierHotkeys()
        {
            if (!confirmSingleModifierHotkeys.Checked)
            {
                return true;
            }

            if (!HotkeyDefinition.IsSingleModifierHotkey(showHotkey.Text) &&
                !HotkeyDefinition.IsSingleModifierHotkey(toggleHotkey.Text) &&
                !HotkeyDefinition.IsSingleModifierHotkey(saveCurrentClipboardHotkey.Text) &&
                !HotkeyDefinition.IsSingleModifierHotkey(quickClipHotkey.Text))
            {
                return true;
            }

            bool suppressFuturePrompts;
            var accepted = SingleModifierHotkeyConfirmationForm.Ask(
                this,
                "One of your global hotkeys uses only one modifier. Clipman allows this for compatibility, but it is more likely to conflict with other apps or keyboard layouts. Keep this hotkey anyway?",
                out suppressFuturePrompts);
            if (accepted)
            {
                if (suppressFuturePrompts)
                {
                    confirmSingleModifierHotkeys.Checked = false;
                    settings.ConfirmSingleModifierHotkeys = false;
                }
                return true;
            }

            preferencesTabs.SelectedIndex = 2;
            showHotkey.Focus();
            return false;
        }

        private bool ValidateDatabasePasswordInput(bool showMessage)
        {
            if ((databasePassword.Text.Length > 0 || databasePasswordConfirm.Text.Length > 0) &&
                !string.Equals(databasePassword.Text, databasePasswordConfirm.Text, StringComparison.Ordinal))
            {
                if (showMessage)
                {
                    MessageBox.Show(this, "The history password and confirmation do not match.", "Clipman history password", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    databasePasswordConfirm.Focus();
                }
                return false;
            }

            if (IsServerStorageSelected() && !HasEffectiveDatabasePassword())
            {
                if (showMessage)
                {
                    MessageBox.Show(
                        this,
                        "Clipman Server requires a history password. Enter and confirm a unique password before connecting. This prevents an unencrypted history and avoids accidentally sharing a database with another user who chose no password.",
                        "Clipman Server history password",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    databasePassword.Focus();
                }
                return false;
            }

            return true;
        }

        private bool IsServerStorageSelected()
        {
            return string.Equals(StoredStorageMode(Convert.ToString(storageMode.SelectedItem)), "Server", StringComparison.OrdinalIgnoreCase);
        }

        private bool HasEffectiveDatabasePassword()
        {
            return databasePassword.Text.Length > 0 ||
                (!passwordClearRequested && settings.DatabaseEncryptionEnabled);
        }

        private void BrowseDatabase()
        {
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Choose the Clipman data folder. Clipman will use clipman-history.clipdb inside this folder.";
                dialog.ShowNewFolderButton = true;
                var dir = DisplayDatabaseFolder(databasePath.Text);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                {
                    dialog.SelectedPath = dir;
                }

                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    databasePath.Text = dialog.SelectedPath;
                    settings.UseDefaultDatabasePath = IsCurrentDefaultDatabasePath(DatabasePathFromFolderOrFile(dialog.SelectedPath));
                    ApplyNow();
                }
            }
        }

        private void AddRunningApplication()
        {
            using (var dialog = new RunningProcessPickerForm())
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                var processName = NormalizeProcessName(dialog.SelectedProcessName);
                if (string.IsNullOrEmpty(processName)) return;

                var existing = ignoredProcesses.Lines
                    .Select(l => NormalizeProcessName(l))
                    .Where(l => l.Length > 0)
                    .ToList();
                if (!existing.Contains(processName, StringComparer.OrdinalIgnoreCase))
                {
                    var lines = ignoredProcesses.Lines
                        .Select(l => l.Trim())
                        .Where(l => l.Length > 0)
                        .ToList();
                    lines.Add(processName);
                    ignoredProcesses.Text = string.Join(Environment.NewLine, lines);
                    ApplyNow();
                }
            }
        }

        private void GenerateDatabasePassword()
        {
            var password = DatabasePasswordProtector.GeneratePassword();
            databasePassword.Text = password;
            databasePasswordConfirm.Text = password;
            copySensitiveText(password);
            ApplyNow();
            MessageBox.Show(this, "A new history password was generated and copied to the Windows clipboard. Clipman will not save this generated password in clipboard history. Save it somewhere safe and enter it on each computer that shares this Clipman database.", "Clipman history password", MessageBoxButtons.OK, MessageBoxIcon.Information);
            databasePassword.Focus();
        }

        private void UseNoDatabasePassword()
        {
            if (IsServerStorageSelected())
            {
                MessageBox.Show(this, "Clipman Server requires a history password. Switch to local or shared-folder storage before removing the password.", "Clipman Server history password", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                databasePassword.Focus();
                return;
            }

            if (settings.DatabaseEncryptionEnabled || !string.IsNullOrWhiteSpace(settings.ProtectedDatabasePassword))
            {
                var result = MessageBox.Show(this, "Remove the saved history password and rewrite the Clipman database without password encryption?", "Clipman history password", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (result != DialogResult.Yes) return;
            }

            databasePassword.Text = string.Empty;
            databasePasswordConfirm.Text = string.Empty;
            settings.ProtectedDatabasePassword = string.Empty;
            settings.PlainDatabasePassword = string.Empty;
            passwordClearRequested = true;
            settings.PasswordClearRequested = true;
            settings.RememberDatabasePassword = false;
            settings.DatabaseEncryptionEnabled = false;
            rememberDatabasePassword.Checked = false;
            ApplyNow();
            MessageBox.Show(this, "Clipman will use this database without a history password.", "Clipman history password", MessageBoxButtons.OK, MessageBoxIcon.Information);
            databasePassword.Focus();
        }

        private void ToggleDatabasePasswordVisibility()
        {
            var hidden = !showDatabasePassword.Checked;
            databasePassword.UseSystemPasswordChar = hidden;
            databasePasswordConfirm.UseSystemPasswordChar = hidden;
        }

        private static AppSettings CloneSettings(AppSettings current)
        {
            return new AppSettings
            {
                DeviceName = current.DeviceName,
                ShowHistoryHotkey = current.ShowHistoryHotkey,
                ToggleActiveHotkey = current.ToggleActiveHotkey,
                SaveCurrentClipboardHotkey = current.SaveCurrentClipboardHotkey,
                QuickClipHotkey = current.QuickClipHotkey,
                QuickCopyHotkeys = current.QuickCopyHotkeys == null
                    ? new List<QuickCopyBinding>()
                    : current.QuickCopyHotkeys.Select(b => new QuickCopyBinding { EntryId = b.EntryId, Hotkey = b.Hotkey, Mode = QuickPasteModes.Normalize(b.Mode) }).ToList(),
                AutoCopyLatestRemoteText = current.AutoCopyLatestRemoteText,
                PasteAfterEnter = current.PasteAfterEnter,
                DynamicHistoryMode = current.DynamicHistoryMode,
                RemoveDuplicates = current.RemoveDuplicates,
                SoundsEnabled = current.SoundsEnabled,
                ClipMergeEnabled = current.ClipMergeEnabled,
                ClipMergeWindowMilliseconds = current.ClipMergeWindowMilliseconds,
                ClipMergeSeparatorMode = current.ClipMergeSeparatorMode,
                ClipMergeCustomSeparator = current.ClipMergeCustomSeparator,
                MultipleEntrySeparatorMode = current.MultipleEntrySeparatorMode,
                MultipleEntryCustomSeparator = current.MultipleEntryCustomSeparator,
                SaveListPosition = current.SaveListPosition,
                Active = current.Active,
                DatabasePath = current.DatabasePath,
                StorageMode = current.StorageMode,
                ServerUrl = current.ServerUrl,
                ServerCaCertPem = current.ServerCaCertPem,
                ServerCaHost = current.ServerCaHost,
                ServerToken = current.ServerToken,
                ProtectedServerToken = current.ProtectedServerToken,
                LastSelectedIndex = current.LastSelectedIndex,
                LastSelectedTab = current.LastSelectedTab,
                LastPreferencesTab = current.LastPreferencesTab,
                MaxHistoryEntries = current.MaxHistoryEntries,
                MaxHistoryDays = current.MaxHistoryDays,
                IgnoredProcesses = current.IgnoredProcesses == null ? new List<string>() : new List<string>(current.IgnoredProcesses),
                SortMode = current.SortMode,
                SortDescending = current.SortDescending,
                FileHistorySortMode = current.FileHistorySortMode,
                FileHistorySortDescending = current.FileHistorySortDescending,
                SendToEnabled = current.SendToEnabled,
                ShowHistoryAfterSendTo = current.ShowHistoryAfterSendTo,
                GroupFilter = current.GroupFilter,
                HistoryFilterType = current.HistoryFilterType,
                DeviceFilter = current.DeviceFilter,
                ConfirmDeletions = current.ConfirmDeletions,
                ConfirmSingleModifierHotkeys = current.ConfirmSingleModifierHotkeys,
                ConfirmWebsiteTitleRequests = current.ConfirmWebsiteTitleRequests,
                AutoNameCopiedWebsiteLinks = current.AutoNameCopiedWebsiteLinks,
                DuplicateMode = current.DuplicateMode,
                AutoGroupByApp = current.AutoGroupByApp,
                AutoRemoveUrlTracking = current.AutoRemoveUrlTracking,
                LinksHistoryEnabled = current.LinksHistoryEnabled,
                RichTextHistoryEnabled = current.RichTextHistoryEnabled,
                IncludeImagesInRichText = current.IncludeImagesInRichText,
                AutoAddImageFilesToRichText = current.AutoAddImageFilesToRichText,
                LastSelectedHistoryTab = current.LastSelectedHistoryTab,
                HistoryTabOrder = HistoryTabs.NormalizeOrder(current.HistoryTabOrder),
                AutoRemoveUnavailableFileHistoryEvents = current.AutoRemoveUnavailableFileHistoryEvents,
                DiagnosticsFileHistoryLimit = current.DiagnosticsFileHistoryLimit,
                RunAtStartup = current.RunAtStartup,
                CaptureClipboardOnStartup = current.CaptureClipboardOnStartup,
                UpdateCheckFrequency = current.UpdateCheckFrequency,
                InstallUpdatesSilently = current.InstallUpdatesSilently,
                DatabaseEncryptionEnabled = current.DatabaseEncryptionEnabled,
                RememberDatabasePassword = current.RememberDatabasePassword,
                ProtectedDatabasePassword = current.ProtectedDatabasePassword,
                PlainDatabasePassword = string.Empty,
                PasswordClearRequested = false,
                UseDefaultDatabasePath = current.UseDefaultDatabasePath,
                SensitiveDataMode = SensitiveDataExclusion.NormalizeMode(current.SensitiveDataMode),
                SensitiveDataPresetIds = current.SensitiveDataPresetIds == null ? new List<string>() : new List<string>(current.SensitiveDataPresetIds)
            };
        }

        private static bool IsCurrentDefaultDatabasePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return true;
            try
            {
                var appDirectory = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
                var defaultPath = Path.Combine(appDirectory, "Settings", "clipman-history.clipdb");
                return string.Equals(Path.GetFullPath(path), Path.GetFullPath(defaultPath), StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static string DisplayDatabaseFolder(string path)
        {
            var resolved = DatabasePathFromFolderOrFile(path);
            if (string.IsNullOrWhiteSpace(resolved))
            {
                return Path.Combine(AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar), "Settings");
            }

            var fileName = Path.GetFileName(resolved);
            if (string.Equals(Path.GetExtension(fileName), ".clipdb", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(fileName, "clipman-history.clipdb", StringComparison.OrdinalIgnoreCase))
            {
                return resolved;
            }

            if (Directory.Exists(resolved))
            {
                return resolved;
            }

            var directory = Path.GetDirectoryName(resolved);
            return string.IsNullOrWhiteSpace(directory) ? resolved : directory;
        }

        private static string DatabasePathFromFolderOrFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;

            var trimmed = path.Trim();
            if (trimmed.Length >= 2 && trimmed[0] == '"' && trimmed[trimmed.Length - 1] == '"')
            {
                trimmed = trimmed.Substring(1, trimmed.Length - 2);
            }
            if (string.IsNullOrWhiteSpace(trimmed) || trimmed.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return string.Empty;

            if (Directory.Exists(trimmed))
            {
                return Path.Combine(trimmed, "clipman-history.clipdb");
            }

            var fileName = Path.GetFileName(trimmed);
            if (string.Equals(fileName, "clipman-history.clipdb", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(Path.GetExtension(fileName), ".clipdb", StringComparison.OrdinalIgnoreCase))
            {
                return trimmed;
            }

            return Path.Combine(trimmed, "clipman-history.clipdb");
        }

        private static TableLayoutPanel NewRows()
        {
            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                Padding = new Padding(12),
                AutoScroll = true
            };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 185));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            return panel;
        }

        private static void AddRow(TableLayoutPanel panel, string labelText, Control control)
        {
            if (string.IsNullOrWhiteSpace(control.AccessibleName) && !(control is Panel))
                control.AccessibleName = labelText.Replace("&", "").Trim().TrimEnd(':');
            var row = panel.RowCount++;
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.Controls.Add(new Label { Text = labelText, AutoSize = true, Padding = new Padding(0, 5, 0, 8) }, 0, row);
            control.Margin = new Padding(3, 3, 3, 8);
            panel.Controls.Add(control, 1, row);
        }

        private static void AddFullRow(TableLayoutPanel panel, Control control)
        {
            var row = panel.RowCount++;
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            control.Margin = new Padding(3, 3, 3, 8);
            panel.Controls.Add(control, 0, row);
            panel.SetColumnSpan(control, 2);
        }

        private static Label NewNote(string text)
        {
            return new Label { Text = text, AutoSize = true, MaximumSize = new System.Drawing.Size(690, 0) };
        }

        private static TextBox NewTextBox(string text)
        {
            return new TextBox { Width = 455, Text = text ?? string.Empty };
        }

        private static NumericUpDown NewNumeric(int value, int min, int max, int increment)
        {
            return new NumericUpDown { Width = 110, Minimum = min, Maximum = max, Increment = increment, Value = value };
        }

        private static ComboBox NewComboBox(string accessibleName, IEnumerable<string> items, string selected)
        {
            var combo = new ComboBox
            {
                Width = 190,
                DropDownStyle = ComboBoxStyle.DropDownList,
                AccessibleName = accessibleName
            };
            foreach (var item in items) combo.Items.Add(item);
            combo.SelectedItem = selected;
            if (combo.SelectedIndex < 0) combo.SelectedIndex = 0;
            return combo;
        }

        private static TextBox NewHotkeyBox(string text, string accessibleName)
        {
            var box = new HotkeyCaptureBox
            {
                Width = 180,
                Text = text ?? string.Empty,
                ReadOnly = false,
                ShortcutsEnabled = false,
                AccessibleName = accessibleName,
                AccessibleDescription = "Press a global key combination. Two modifiers are safest, such as Control Alt Backslash, Windows Alt H, or Control Shift H. One modifier is allowed only with function keys, Grave, or Backslash. Press Delete or Backspace to clear this hotkey. Modifier-only and unsafe Windows shortcuts are rejected."
            };
            box.KeyDown += HotkeyBoxKeyDown;
            box.KeyPress += SuppressHotkeyTextInput;
            return box;
        }

        private static CheckBox NewCheckBox(string text, bool isChecked)
        {
            return new CheckBox { Text = text, Width = 680, Checked = isChecked, AutoSize = true };
        }

        private static string NormalizeProcessName(string processName)
        {
            if (string.IsNullOrWhiteSpace(processName)) return string.Empty;
            var trimmed = processName.Trim();
            return trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                ? Path.GetFileNameWithoutExtension(trimmed)
                : trimmed;
        }

        private static int Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static string DisplayUpdateFrequency(string value)
        {
            var stored = StoredUpdateFrequency(value);
            if (string.Equals(stored, "Startup", StringComparison.OrdinalIgnoreCase)) return "At startup";
            if (string.Equals(stored, "Hourly", StringComparison.OrdinalIgnoreCase)) return "Hourly";
            if (string.Equals(stored, "Daily", StringComparison.OrdinalIgnoreCase)) return "Daily";
            return "Never";
        }

        private static string StoredUpdateFrequency(string value)
        {
            if (string.Equals(value, "At startup", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "Startup", StringComparison.OrdinalIgnoreCase))
            {
                return "Startup";
            }
            if (string.Equals(value, "Hourly", StringComparison.OrdinalIgnoreCase)) return "Hourly";
            if (string.Equals(value, "Daily", StringComparison.OrdinalIgnoreCase)) return "Daily";
            return "Never";
        }

        private static string DisplayDuplicateMode(string value)
        {
            if (string.Equals(value, "Ignore", StringComparison.OrdinalIgnoreCase)) return "Ignore";
            if (string.Equals(value, "KeepBoth", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "Keep both", StringComparison.OrdinalIgnoreCase))
            {
                return "Keep both";
            }
            return "Move to top";
        }

        private static string StoredDuplicateMode(string value)
        {
            if (string.Equals(value, "Ignore", StringComparison.OrdinalIgnoreCase)) return "Ignore";
            if (string.Equals(value, "Keep both", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "KeepBoth", StringComparison.OrdinalIgnoreCase))
            {
                return "KeepBoth";
            }
            return "MoveToTop";
        }

        private static string DisplayClipMergeSeparator(string value)
        {
            switch ((value ?? string.Empty).Trim().ToUpperInvariant())
            {
                case "BLANKLINE": return "Blank line";
                case "SPACE": return "Space";
                case "COMMASPACE": return "Comma and space";
                case "CUSTOM": return "Custom";
                default: return "New line";
            }
        }

        private static string StoredClipMergeSeparator(string value)
        {
            if (string.Equals(value, "Blank line", StringComparison.OrdinalIgnoreCase)) return "BlankLine";
            if (string.Equals(value, "Space", StringComparison.OrdinalIgnoreCase)) return "Space";
            if (string.Equals(value, "Comma and space", StringComparison.OrdinalIgnoreCase)) return "CommaSpace";
            if (string.Equals(value, "Custom", StringComparison.OrdinalIgnoreCase)) return "Custom";
            return "NewLine";
        }

        private static string DisplayMultipleEntrySeparator(string value)
        {
            switch (MultipleEntrySeparator.NormalizeMode(value))
            {
                case "None": return "No separator";
                case "NewLine": return "New line";
                case "Space": return "Space";
                case "CommaSpace": return "Comma and space";
                case "Custom": return "Custom";
                default: return "Blank line";
            }
        }

        private static string StoredMultipleEntrySeparator(string value)
        {
            if (string.Equals(value, "No separator", StringComparison.OrdinalIgnoreCase)) return "None";
            if (string.Equals(value, "New line", StringComparison.OrdinalIgnoreCase)) return "NewLine";
            if (string.Equals(value, "Space", StringComparison.OrdinalIgnoreCase)) return "Space";
            if (string.Equals(value, "Comma and space", StringComparison.OrdinalIgnoreCase)) return "CommaSpace";
            if (string.Equals(value, "Custom", StringComparison.OrdinalIgnoreCase)) return "Custom";
            return "BlankLine";
        }

        private static string DisplayStorageMode(string value)
        {
            return string.Equals(value, "Server", StringComparison.OrdinalIgnoreCase)
                ? "Clipman Server"
                : "Local or shared folder";
        }

        private static string StoredStorageMode(string value)
        {
            return string.Equals(value, "Clipman Server", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(value, "Server", StringComparison.OrdinalIgnoreCase)
                ? "Server"
                : "File";
        }

        private static void UpdateTextIfChanged(TextBox box, string value)
        {
            var normalized = value ?? string.Empty;
            if (box != null && !string.Equals(box.Text, normalized, StringComparison.Ordinal))
            {
                var selectionStart = Math.Min(box.SelectionStart, normalized.Length);
                box.Text = normalized;
                box.SelectionStart = selectionStart;
            }
        }

        private static string DisplaySensitiveDataMode(string value)
        {
            return string.Equals(value, SensitiveDataExclusion.ModeExclude, StringComparison.OrdinalIgnoreCase)
                ? "Exclude from history"
                : "Off";
        }

        private static string StoredSensitiveDataMode(string value)
        {
            return string.Equals(value, "Exclude from history", StringComparison.OrdinalIgnoreCase)
                ? SensitiveDataExclusion.ModeExclude
                : SensitiveDataExclusion.ModeOff;
        }

        private static bool HotkeysConflict(params string[] hotkeys)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var hotkey in hotkeys ?? Enumerable.Empty<string>())
            {
                var normalized = (hotkey ?? string.Empty).Trim();
                if (normalized.Length == 0) continue;
                if (!seen.Add(normalized)) return true;
            }
            return false;
        }

        private bool ConflictsWithQuickPasteHotkey(string hotkey)
        {
            var normalized = (hotkey ?? string.Empty).Trim();
            return normalized.Length > 0 && (settings.QuickCopyHotkeys ?? new List<QuickCopyBinding>())
                .Any(binding => string.Equals((binding.Hotkey ?? string.Empty).Trim(), normalized, StringComparison.OrdinalIgnoreCase));
        }

        private static void HotkeyBoxKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyData == Keys.F1) return;
            if (e.KeyCode == Keys.Tab || e.KeyCode == Keys.Escape || e.KeyCode == Keys.Enter)
            {
                return;
            }

            e.Handled = true;
            e.SuppressKeyPress = true;
            if (e.KeyCode == Keys.Back || e.KeyCode == Keys.Delete)
            {
                ((TextBox)sender).Clear();
                return;
            }

            if (HotkeyDefinition.IsModifierOnly(e.KeyData))
            {
                return;
            }

            var text = HotkeyDefinition.FromKeys(e.KeyData);
            HotkeyDefinition parsed;
            if (!string.IsNullOrWhiteSpace(text) && HotkeyDefinition.TryParse(text, out parsed))
            {
                ((TextBox)sender).Text = text;
                return;
            }

            System.Media.SystemSounds.Beep.Play();
        }

        private static void SuppressHotkeyTextInput(object sender, KeyPressEventArgs e)
        {
            e.Handled = true;
        }
    }
}

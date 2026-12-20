import unittest
from unittest import mock

import clipman
from gi.repository import Gtk


class HotkeyCaptureTests(unittest.TestCase):
    def test_registered_shortcut_records_in_active_window_and_runs_after_blur(self):
        window = Gtk.Window()
        fields = Gtk.Box()
        recorder = clipman.HotkeyEntry("", "Show history hotkey")
        normal = Gtk.Entry()
        fields.append(recorder)
        fields.append(normal)
        window.set_child(fields)
        self.addCleanup(window.destroy)
        application = mock.Mock()
        application.handle_global_hotkey = clipman.ClipmanApplication.handle_global_hotkey.__get__(application)
        service = clipman.GlobalHotkeys(application)
        event = {"event": "activated", "action": "toggle", "accelerator": "<Control><Alt>grave"}

        with mock.patch.object(Gtk.Window, "get_toplevels", return_value=[window]), \
             mock.patch.object(Gtk.Window, "is_active", return_value=True):
            recorder.grab_focus()
            service._deliver(event, service.generation)
            self.assertEqual(recorder.get_accelerator(), "<Control><Alt>grave")
            application.toggle_monitoring.assert_not_called()

            normal.grab_focus()
            service._deliver(event, service.generation)
            application.toggle_monitoring.assert_called_once()

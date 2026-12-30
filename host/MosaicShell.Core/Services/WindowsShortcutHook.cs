using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MosaicShell.Core.Services
{
    /// <summary>
    /// Takes shortcuts that Windows keeps for itself, which RegisterHotKey cannot: a low-level keyboard hook sees them
    /// first and presses <see cref="StandIn"/> in place of their key. The caller registers that as an ordinary hotkey, so
    /// Windows lets the overlay take the focus and does not open Start when the Win key goes up. The hook has a thread of
    /// its own, because Windows drops one that answers late, and is there only while it has a shortcut to take.
    /// </summary>
    internal sealed class WindowsShortcutHook : IDisposable
    {
        /// <summary>A virtual key that no keyboard has.</summary>
        public const int StandIn = 0xE8;

        private readonly WindowsMessageWindow _window = new("MosaicShell.ShortcutHook", static (_, _, _) => false);
        private readonly Dictionary<string, SystemShortcut> _shortcuts = [with(StringComparer.OrdinalIgnoreCase)];
        private readonly HOOKPROC _onKey;
        private UnhookWindowsHookExSafeHandle? _hook;

        public WindowsShortcutHook()
        {
            _onKey = OnKey;
        }

        /// <summary>False when Windows allows no hook.</summary>
        public bool Add(string id, ModifierKeys modifiers, int virtualKey)
        {
            return _window.Run(() =>
            {
                if (_hook is null)
                {
                    UnhookWindowsHookExSafeHandle hook = PInvoke.SetWindowsHookEx(WINDOWS_HOOK_ID.WH_KEYBOARD_LL, _onKey, PInvoke.GetModuleHandle((string?)null), 0);
                    if (hook.IsInvalid)
                    {
                        return false;
                    }

                    _hook = hook;
                }

                _shortcuts[id] = new SystemShortcut(modifiers, virtualKey);
                return true;
            }, fallback: false);
        }

        public void Remove(string id)
        {
            _ = _window.Run(() =>
            {
                if (_shortcuts.Remove(id) && _shortcuts.Count == 0)
                {
                    Unhook();
                }

                return true;
            }, fallback: false);
        }

        public void Dispose()
        {
            _ = _window.Run(() =>
            {
                _shortcuts.Clear();
                Unhook();
                return true;
            }, fallback: false);
            _window.Dispose();
        }

        private void Unhook()
        {
            _hook?.Dispose();
            _hook = null;
        }

        private LRESULT OnKey(int code, WPARAM message, LPARAM data)
        {
            if (code >= 0)
            {
                KBDLLHOOKSTRUCT key = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(data);
                bool down = (uint)message.Value is PInvoke.WM_KEYDOWN or PInvoke.WM_SYSKEYDOWN;
                ModifierKeys held = Held();
                foreach (SystemShortcut shortcut in _shortcuts.Values)
                {
                    HookedPress press = shortcut.OnKey((int)key.vkCode, down, held, key.time);
                    if (down && (int)key.vkCode == shortcut.Key && held.HasFlag(ModifierKeys.Win) && press != HookedPress.Swallow)
                    {
                        // Tells a press that never came from one that was left alone. Not here: a late answer costs the hook.
                        _ = Task.Run(() => DiagnosticLog.Append("hotkeys.log", $"system shortcut {press} held={held}"));
                    }

                    if (press == HookedPress.Fire)
                    {
                        PressStandIn();
                    }

                    if (press != HookedPress.Pass)
                    {
                        return new LRESULT(1);
                    }
                }
            }

            return PInvoke.CallNextHookEx(null, code, message, data);
        }

        private static ModifierKeys Held()
        {
            return If(VIRTUAL_KEY.VK_CONTROL, ModifierKeys.Control)
                | If(VIRTUAL_KEY.VK_MENU, ModifierKeys.Alt)
                | If(VIRTUAL_KEY.VK_SHIFT, ModifierKeys.Shift)
                | If(VIRTUAL_KEY.VK_LWIN, ModifierKeys.Win)
                | If(VIRTUAL_KEY.VK_RWIN, ModifierKeys.Win);

            static ModifierKeys If(VIRTUAL_KEY key, ModifierKeys modifier)
            {
                return PInvoke.GetAsyncKeyState((int)key) < 0 ? modifier : ModifierKeys.None;
            }
        }

        private static void PressStandIn()
        {
            INPUT down = new() { type = INPUT_TYPE.INPUT_KEYBOARD };
            down.Anonymous.ki.wVk = (VIRTUAL_KEY)StandIn;
            INPUT up = down;
            up.Anonymous.ki.dwFlags = KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP;
            _ = PInvoke.SendInput([down, up], Marshal.SizeOf<INPUT>());
        }
    }
}

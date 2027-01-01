using System.Diagnostics;
using System.Runtime.InteropServices;
using QikVu.Core.Models;

namespace QikVu.App.Native;

public sealed class KeyboardHookService : IDisposable
{
    private readonly Win32Interop.LowLevelKeyboardProc _proc;
    private IntPtr _hookId = IntPtr.Zero;
    private bool _triggerHeld;
    private TriggerKeyBinding _binding = TriggerKeyBinding.DefaultSpace();

    public KeyboardHookService()
    {
        _proc = HookCallback;
    }

    public bool IsSuspended { get; set; }

    /// <summary>
    /// Predicate invoked synchronously in the hook to check if QikVu should intercept the trigger key right now.
    /// Must execute in &lt; 5ms!
    /// </summary>
    public Func<bool>? ShouldInterceptTriggerKey { get; set; }

    /// <summary>
    /// Predicate invoked synchronously in the hook to check if Escape should be intercepted to dismiss Quick Look.
    /// </summary>
    public Func<bool>? ShouldInterceptEscape { get; set; }

    public event Action? TriggerKeyPressed;
    public event Action? EscapeKeyPressed;

    public void UpdateBinding(TriggerKeyBinding binding)
    {
        _binding = binding.Clone();
        _triggerHeld = false;
    }

    public void Start()
    {
        if (_hookId != IntPtr.Zero) return;
        using var curProcess = Process.GetCurrentProcess();
        using var curModule = curProcess.MainModule;
        IntPtr moduleHandle = Win32Interop.GetModuleHandle(curModule?.ModuleName);
        _hookId = Win32Interop.SetWindowsHookEx(Win32Interop.WH_KEYBOARD_LL, _proc, moduleHandle, 0);
    }

    public void Stop()
    {
        if (_hookId != IntPtr.Zero)
        {
            Win32Interop.UnhookWindowsHookEx(_hookId);
            _hookId = IntPtr.Zero;
        }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && !IsSuspended)
        {
            int msg = wParam.ToInt32();
            var kb = Marshal.PtrToStructure<Win32Interop.KBDLLHOOKSTRUCT>(lParam);
            int vk = (int)kb.vkCode;

            bool isKeyDown = msg is Win32Interop.WM_KEYDOWN or Win32Interop.WM_SYSKEYDOWN;
            bool isKeyUp = msg is Win32Interop.WM_KEYUP or Win32Interop.WM_SYSKEYUP;

            if (isKeyUp && vk == _binding.VirtualKeyCode)
            {
                _triggerHeld = false;
            }
            else if (isKeyDown)
            {
                if (vk == Win32Interop.VK_ESCAPE && (ShouldInterceptEscape?.Invoke() ?? false))
                {
                    EscapeKeyPressed?.Invoke();
                    return (IntPtr)1;
                }

                bool ctrl = Win32Interop.IsKeyDown(Win32Interop.VK_CONTROL);
                bool alt = Win32Interop.IsKeyDown(Win32Interop.VK_MENU);
                bool shift = Win32Interop.IsKeyDown(Win32Interop.VK_SHIFT);
                bool win = Win32Interop.IsKeyDown(Win32Interop.VK_LWIN) || Win32Interop.IsKeyDown(Win32Interop.VK_RWIN);

                if (_binding.Matches(vk, ctrl, alt, shift, win))
                {
                    if (!_triggerHeld && (ShouldInterceptTriggerKey?.Invoke() ?? false))
                    {
                        _triggerHeld = true;
                        TriggerKeyPressed?.Invoke();
                        return (IntPtr)1;
                    }
                    if (_triggerHeld)
                    {
                        // Suppress key auto-repeat while held down
                        return (IntPtr)1;
                    }
                }
            }
        }

        return Win32Interop.CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        Stop();
    }
}

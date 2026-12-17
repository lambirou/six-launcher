using System.Runtime.InteropServices;
using Avalonia.Input;
using Avalonia.Threading;

namespace SixLauncher;

internal sealed partial class Launcher
{
    [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
    private static extern uint ReadController(uint index, out PadState state);

    [StructLayout(LayoutKind.Sequential)]
    private struct PadState
    {
        public uint Packet;
        public ushort Buttons;
        public byte LT, RT;
        public short LX, LY, RX, RY;
    }

    private void StartController()
    {
        if (!OperatingSystem.IsWindows())
            return;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
        ushort previous = 0;
        timer.Tick += (_, _) =>
        {
            if (!View.IsActive || busy)
                return;
            PadState info;
            try
            {
                if (ReadController(0, out info) != 0) { previous = 0; return; }
            }
            catch (DllNotFoundException) { timer.Stop(); return; }
            catch (EntryPointNotFoundException) { timer.Stop(); return; }
            int pressed = info.Buttons & ~previous;
            previous = info.Buttons;
            switch (pressed)
            {
                case 1: HandleKey(Key.Up); break;
                case 2: HandleKey(Key.Down); break;
                case 4: HandleKey(Key.Left); break;
                case 8: HandleKey(Key.Right); break;
                case 256: HandleKey(Key.Q); break;
                case 512: HandleKey(Key.E); break;
                case 4096: HandleKey(Key.Enter); break;
                case 8192: HandleKey(Key.Escape); break;
                case 16384 when page == SettingsPage && tabs.Children.Count > 0:
                    Guard(() => ChangeGroup((group + 1) % tabs.Children.Count)); break;
                case 32768 when LaunchSupported: Guard(Play); break;
            }
        };
        View.Closed += (_, _) => timer.Stop();
        timer.Start();
    }
}

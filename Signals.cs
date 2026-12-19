using System;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;

namespace ReviewDesk
{
    internal static class Signals
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct LastInput
        {
            internal uint Size, Time;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct UserObjectFlags
        {
            internal int Inherit, Reserved;
            internal uint Flags;
        }

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint rights, bool inherit, uint pid);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder name, ref int capacity);
        [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LastInput info);
        [DllImport("user32.dll")] private static extern IntPtr GetProcessWindowStation();
        [DllImport("user32.dll")] private static extern IntPtr GetThreadDesktop(uint thread);
        [DllImport("user32.dll")] private static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint rights);
        [DllImport("user32.dll")] private static extern bool CloseDesktop(IntPtr desktop);
        [DllImport("user32.dll", EntryPoint = "GetUserObjectInformationW", ExactSpelling = true)]
        private static extern bool ReadFlags(IntPtr handle, int index, out UserObjectFlags data, int size, out int required);
        [DllImport("user32.dll", EntryPoint = "GetUserObjectInformationW", ExactSpelling = true, CharSet = CharSet.Unicode)]
        private static extern bool ReadName(IntPtr handle, int index, StringBuilder data, int size, out int required);
        [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode)]
        private static extern bool WTSQuerySessionInformation(IntPtr server, int session, int info, out IntPtr buffer, out int bytes);
        [DllImport("wtsapi32.dll")] private static extern void WTSFreeMemory(IntPtr buffer);

        internal static string Foreground()
        {
            try
            {
                uint pid;
                if (GetWindowThreadProcessId(GetForegroundWindow(), out pid) == 0 || pid == 0) return "";
                if (pid == GetCurrentProcessId()) return "@self";
                IntPtr process = OpenProcess(0x1000, false, pid); // PROCESS_QUERY_LIMITED_INFORMATION
                if (process == IntPtr.Zero) return "";
                try
                {
                    var image = new StringBuilder(1024);
                    int len = image.Capacity;
                    if (!QueryFullProcessImageName(process, 0, image, ref len)) return "";
                    return Path.GetFileNameWithoutExtension(image.ToString());
                }
                finally { CloseHandle(process); }
            }
            catch { return ""; }
        }

        internal static double IdleSeconds()
        {
            var info = new LastInput { Size = (uint)Marshal.SizeOf(typeof(LastInput)) };
            if (!GetLastInputInfo(ref info)) return 0;
            // Both clocks count milliseconds modulo 2^32, including across wraparound.
            return unchecked((uint)Environment.TickCount - info.Time) / 1000.0;
        }

        private static string DesktopName(IntPtr desktop)
        {
            var name = new StringBuilder(256);
            int needed;
            return desktop != IntPtr.Zero && ReadName(desktop, 2, name, name.Capacity * 2, out needed)
                ? name.ToString() : "";
        }

        internal static bool DesktopLocked()
        {
            try
            {
                int size;
                UserObjectFlags station;
                if (!ReadFlags(GetProcessWindowStation(), 1, out station, Marshal.SizeOf(typeof(UserObjectFlags)), out size)
                    || (station.Flags & 1) == 0) return true; // WSF_VISIBLE

                // A disconnected remote session can retain its normal input desktop.
                IntPtr status;
                if (WTSQuerySessionInformation(IntPtr.Zero, -1, 8, out status, out size)) // WTSConnectState
                {
                    try { if (size >= 4 && Marshal.ReadInt32(status) != 0) return true; }
                    finally { WTSFreeMemory(status); }
                }

                // Lock and secure prompts use a different or inaccessible desktop.
                IntPtr input = OpenInputDesktop(0, false, 1); // DESKTOP_READOBJECTS
                if (input == IntPtr.Zero) return true;
                try
                {
                    string name = DesktopName(input);
                    return name.Length == 0 || !String.Equals(name, DesktopName(GetThreadDesktop(GetCurrentThreadId())),
                                                              StringComparison.OrdinalIgnoreCase);
                }
                finally { CloseDesktop(input); }
            }
            catch { return true; }
        }

        private static readonly Lazy<SoundPlayer> Bell = new Lazy<SoundPlayer>(CreateBell);

        internal static void Chime()
        {
            try { Bell.Value.Play(); }
            catch { /* The visual prompt still works if audio is unavailable. */ }
        }

        private static double Note(double time, double frequency, double length)
        {
            if (time < 0 || time >= length) return 0;
            double attack = Math.Min(time / 0.014, 1);
            double fade = 0.5 + 0.5 * Math.Cos(Math.PI * time / length);
            double phase = 2 * Math.PI * frequency * time;
            return attack * fade * Math.Exp(-3 * time) * (Math.Sin(phase) + 0.09 * Math.Sin(2 * phase));
        }

        private static SoundPlayer CreateBell()
        {
            const int rate = 22050, count = rate * 7 / 10;
            var stream = new MemoryStream(44 + count * 2);
            using (var writer = new BinaryWriter(stream, Encoding.ASCII, true))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + count * 2);
                writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(rate);
                writer.Write(rate * 2);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(count * 2);
                for (int i = 0; i < count; i++)
                {
                    double t = (double)i / rate;
                    writer.Write((short)(7900 * (Note(t, 523.25, 0.39) + Note(t - 0.185, 659.25, 0.50))));
                }
            }
            stream.Position = 0;
            var player = new SoundPlayer(stream);
            player.Load();
            return player;
        }
    }
}

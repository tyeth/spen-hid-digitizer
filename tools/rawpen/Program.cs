using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Logs raw HID reports from digitizer pens (page 0x0D usage 0x02/0x01), plus WM_POINTER pen info
// for pointer messages that land on our (invisible) window. Exits after N seconds.
class RawPen : NativeWindow
{
    [StructLayout(LayoutKind.Sequential)] struct RAWINPUTDEVICE { public ushort Page, Usage; public uint Flags; public IntPtr Target; }
    [StructLayout(LayoutKind.Sequential)] struct RAWINPUTHEADER { public uint Type, Size; public IntPtr Device, wParam; }
    [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] d, uint n, uint size);
    [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr h, uint cmd, IntPtr data, ref uint size, uint hdr);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint GetRawInputDeviceInfo(IntPtr dev, uint cmd, System.Text.StringBuilder data, ref uint size);
    const uint RIDEV_INPUTSINK = 0x100, RID_INPUT = 0x10000003, RIDI_DEVICENAME = 0x20000007;
    int count;

    RawPen()
    {
        CreateHandle(new CreateParams());
        var devs = new[] {
            new RAWINPUTDEVICE { Page = 0x0D, Usage = 0x02, Flags = RIDEV_INPUTSINK, Target = Handle },
            new RAWINPUTDEVICE { Page = 0x0D, Usage = 0x01, Flags = RIDEV_INPUTSINK, Target = Handle },
        };
        Console.WriteLine($"register: {RegisterRawInputDevices(devs, (uint)devs.Length, (uint)Marshal.SizeOf<RAWINPUTDEVICE>())} err={Marshal.GetLastWin32Error()}");
    }

    protected override unsafe void WndProc(ref Message m)
    {
        if (m.Msg == 0x00FF) // WM_INPUT
        {
            uint size = 0, hdr = (uint)Marshal.SizeOf<RAWINPUTHEADER>();
            GetRawInputData(m.LParam, RID_INPUT, IntPtr.Zero, ref size, hdr);
            var buf = Marshal.AllocHGlobal((int)size);
            try
            {
                GetRawInputData(m.LParam, RID_INPUT, buf, ref size, hdr);
                var h = Marshal.PtrToStructure<RAWINPUTHEADER>(buf);
                if (h.Type == 2) // RIM_TYPEHID
                {
                    byte* p = (byte*)buf + hdr;
                    uint sz = *(uint*)p, n = *(uint*)(p + 4);
                    byte* r = p + 8;
                    count++;
                    if (count <= 3) { uint len = 512; var sb = new System.Text.StringBuilder(512); GetRawInputDeviceInfo(h.Device, RIDI_DEVICENAME, sb, ref len); Console.WriteLine($"device: {sb}"); }
                    var hex = BitConverter.ToString(new ReadOnlySpan<byte>(r, (int)sz).ToArray());
                    string decoded = sz >= 8 ? $"flags={r[1]:X2} x={r[2] | r[3] << 8} y={r[4] | r[5] << 8} p={r[6] | r[7] << 8}" : "";
                    if (count <= 10 || count % 20 == 0) Console.WriteLine($"#{count} {hex}  {decoded}");
                }
            }
            finally { Marshal.FreeHGlobal(buf); }
        }
        base.WndProc(ref m);
    }

    [STAThread]
    static void Main(string[] a)
    {
        int secs = a.Length > 0 ? int.Parse(a[0]) : 30;
        var w = new RawPen();
        var t = new Timer { Interval = secs * 1000 };
        t.Tick += (_, _) => { Console.WriteLine($"done, {w.count} reports"); Application.Exit(); };
        t.Start();
        Console.WriteLine("listening");
        Application.Run();
    }
}

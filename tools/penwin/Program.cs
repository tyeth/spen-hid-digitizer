using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Full-screen, nearly transparent, topmost window that logs WM_POINTER pen messages with pressure.
class PenWin : Form
{
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct POINTER_INFO {
        public int pointerType; public uint pointerId, frameId, pointerFlags; public IntPtr sourceDevice, hwndTarget;
        public POINT ptPixelLocation, ptHimetricLocation, ptPixelLocationRaw, ptHimetricLocationRaw;
        public uint dwTime, historyCount; public int InputData; public uint dwKeyStates; public ulong PerformanceCount; public int ButtonChangeType; }
    [StructLayout(LayoutKind.Sequential)] struct POINTER_PEN_INFO { public POINTER_INFO pointerInfo; public uint penFlags, penMask, pressure, rotation; public int tiltX, tiltY; }
    [DllImport("user32.dll")] static extern bool GetPointerPenInfo(uint id, out POINTER_PEN_INFO info);
    [DllImport("user32.dll")] static extern bool GetPointerType(uint id, out int type);
    [DllImport("user32.dll")] static extern bool EnableMouseInPointer(bool f);
    int n;

    PenWin()
    {
        FormBorderStyle = FormBorderStyle.None; TopMost = true; ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual; Bounds = Screen.PrimaryScreen.Bounds;
        BackColor = Color.Black; Opacity = 0.02;
    }

    protected override void WndProc(ref Message m)
    {
        // WM_POINTERUPDATE 0x245, DOWN 0x246, UP 0x247, ENTER 0x249, LEAVE 0x24A
        if (m.Msg >= 0x245 && m.Msg <= 0x24A)
        {
            uint id = (uint)((long)m.WParam & 0xFFFF);
            GetPointerType(id, out int type);
            n++;
            if (type == 3 && GetPointerPenInfo(id, out var pi)) // PT_PEN
            {
                if (n <= 15 || n % 10 == 0 || m.Msg != 0x245)
                    Console.WriteLine($"msg=0x{m.Msg:X} pen px=({pi.pointerInfo.ptPixelLocation.X},{pi.pointerInfo.ptPixelLocation.Y}) pressure={pi.pressure} flags=0x{pi.pointerInfo.pointerFlags:X} penFlags=0x{pi.penFlags:X}");
            }
            else if (n <= 5) Console.WriteLine($"msg=0x{m.Msg:X} pointerType={type}");
        }
        base.WndProc(ref m);
    }

    [STAThread]
    static void Main(string[] a)
    {
        int secs = a.Length > 0 ? int.Parse(a[0]) : 30;
        var f = new PenWin();
        var t = new Timer { Interval = secs * 1000 };
        t.Tick += (_, _) => { Console.WriteLine($"done, {f.n} pointer messages"); Application.Exit(); };
        t.Start();
        Console.WriteLine("listening");
        Application.Run(f);
    }
}

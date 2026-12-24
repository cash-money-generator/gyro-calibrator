// GyroCalibrator.exe --selftest : simulated players, plus a check of the real mouse output.
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class SelfTest
{
    static int failures;
    static void Check(string name, bool ok, string detail)
    {
        if (!ok) failures++;
        Console.WriteLine((ok ? "PASS  " : "FAIL  ") + name + "  " + detail);
    }

    // eye = degrees of error the player calls "perfect"; wrongAt = answer number to get wrong.
    static int Play(Search s, double truth, double eye, int wrongAt)
    {
        int n = 0;
        while (n < 80)
        {
            n++;
            double err = 360 * (s.Dots / truth - s.Turns);
            if (Math.Abs(err) <= eye) { s.Perfect(); return n; }
            // A finished result gets one more look; under 1.5 degrees (or a dot) nobody would object.
            if (s.Done && (Math.Abs(err) < 1.5 || Math.Abs(s.Value - truth) * s.Turns <= 1)) return n;
            bool little = err < 0;
            if (n == wrongAt) little = !little;
            if (little) s.TooLittle(); else s.TooMuch();
        }
        return n;
    }

    static void Sweep(string name, double eye, int wrongAt, bool known, double limit, int refine = 1)
    {
        Random r = new Random(1);
        double worst = 0; int most = 0; long sum = 0; const int N = 5000;
        for (int i = 0; i < N; i++)
        {
            double truth = Math.Exp(Math.Log(300) + r.NextDouble() * Math.Log(100000 / 300.0));
            Search s = known ? new Search(truth * (0.7 + 0.6 * r.NextDouble()), true) : new Search(1000, false);
            int n = Play(s, truth, eye, wrongAt);
            if (refine > 1) { s.Turns = refine; n += Play(s, truth, eye, 0); }
            // Steam takes whole numbers, so allow half a dot on top of the percentage.
            double e = Math.Max(0, Math.Abs(Math.Round(s.Value) - truth) - 0.5) / truth;
            worst = Math.Max(worst, e); most = Math.Max(most, n); sum += n;
        }
        Check(name, worst < limit && most < 80, string.Format("worst error {0:0.000}%, answers avg {1:0.0} max {2}",
            worst * 100, sum / (double)N, most));
    }

    // part: search (no mouse movement), mouse, app, or all
    public static int Run(string part)
    {
        if (part == "all" || part == "search") SearchTests();
        Point old = Cursor.Position;
        if (part == "all" || part == "mouse") MouseTests();
        if (part == "all" || part == "app") AppTests();
        Cursor.Position = old;
        return failures;
    }

    static void SearchTests()
    {
        Sweep("typical eye (3 deg)     ", 3, 0, false, 0.0084);
        Sweep("never says perfect      ", 0, 0, false, 0.0042);
        Sweep("starting from old value ", 3, 0, true, 0.0084);
        Sweep("one wrong answer (6th)  ", 3, 6, false, 0.0084);
        Sweep("one wrong answer (9th)  ", 3, 9, false, 0.0084);

        Sweep("then 10 turns to refine ", 3, 0, false, 0.00084, 10);

        Search u = new Search(1000, false);
        u.TooLittle(); double v = u.Value; u.TooMuch(); u.Undo();
        Check("undo restores the value ", u.Value == v, "");

    }

    static void MouseTests()
    {
        using (RawCounter c = new RawCounter())
        {
            int[] sizes = { 1000, 23457, -23457, -1000, 100000, -100000 };
            for (int round = 0; round < 5; round++)
                foreach (int dots in sizes)
                {
                    c.Sum = 0;
                    int sent = 0;
                    // Read input while the spin runs, as a game does.
                    System.Threading.Thread t = new System.Threading.Thread(delegate()
                    { sent = Spinner.Spin(dots, 0.5, delegate { return false; }); });
                    t.Start();
                    while (t.IsAlive) { Application.DoEvents(); System.Threading.Thread.Sleep(1); }
                    DateTime end = DateTime.Now.AddMilliseconds(150);
                    while (DateTime.Now < end) Application.DoEvents();
                    Check("mouse output            ", sent == dots && c.Sum == dots,
                        "asked " + dots + ", sent " + sent + ", Windows received " + c.Sum);
                }
        }
    }

    static void AppTests()
    {
        // The whole app: 3 turns per spin at full speed, with and without auto rewind.
        using (RawCounter c = new RawCounter())
        using (MainForm f = new MainForm())
        {
            IntPtr force = f.Handle;
            f.testing = true;
            f.start.Text = "1000"; f.turns.Value = 3; f.speed.Value = 8;
            Press(f, c, 0, 3000, "F6 spins 3 turns once   ");
            Press(f, c, 1, 0, "F7 leaves the camera    ");
            f.rewind.Checked = true;
            Press(f, c, 0, 3150, "F6 uses the raised value");
            Press(f, c, 2, -3150, "F8 rewinds, no new spin ");
            Press(f, c, 4, 0, "F10 undoes, camera stays");
            Press(f, c, 0, 3150, "F6 back to undone value ");
            Press(f, c, 3, 0, "F9 finishes, no movement");
        }
    }

    static void Press(MainForm f, RawCounter c, int key, int expected, string name)
    {
        c.Sum = 0;
        f.OnHotKey(key);
        DateTime quiet = DateTime.Now.AddMilliseconds(700);
        while (DateTime.Now < quiet)
        {
            if (f.busy) quiet = DateTime.Now.AddMilliseconds(700);
            Application.DoEvents(); System.Threading.Thread.Sleep(1);
        }
        Check(name, c.Sum == expected, "expected " + expected + ", got " + c.Sum + "  [" + f.status.Text.Replace("\n", " ") + "]");
    }

    // Counts injected raw mouse input, the way a raw-input game sees it.
    class RawCounter : NativeWindow, IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct RID { public ushort page, usage; public uint flags; public IntPtr hwnd; }
        [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(RID[] d, uint n, uint size);
        [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr h, uint cmd, byte[] buf, ref uint size, uint header);
        public int Sum;

        public RawCounter()
        {
            CreateHandle(new CreateParams());
            RID[] d = new RID[1];
            d[0].page = 1; d[0].usage = 2; d[0].flags = 0x100; d[0].hwnd = Handle; // INPUTSINK
            if (!RegisterRawInputDevices(d, 1, (uint)Marshal.SizeOf(typeof(RID)))) throw new Exception("raw input failed");
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0xFF)
            {
                int head = 8 + 2 * IntPtr.Size;
                byte[] b = new byte[256]; uint size = 256;
                GetRawInputData(m.LParam, 0x10000003, b, ref size, (uint)head);
                long device = IntPtr.Size == 8 ? BitConverter.ToInt64(b, 8) : BitConverter.ToInt32(b, 8);
                if (device == 0) Sum += BitConverter.ToInt32(b, head + 12); // injected only, ignore the real mouse
            }
            base.WndProc(ref m);
        }
        public void Dispose() { DestroyHandle(); }
    }
}

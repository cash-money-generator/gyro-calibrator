// Finds a game's "Dots per 360" for Steam Input. Build with build.cmd (C# 5, .NET Framework 4).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// The search: turns too little / too much / perfect answers into the next value to try.
class Search
{
    const double Tolerance = 0.003;   // about 1 degree per turn, as fine as one spin can show
    public const double Min = 50, Max = 500000;

    struct State { public double Lo, Hi, Step, Cur; public bool Done; }
    State s;
    Stack<State> history = new Stack<State>();

    public double Value { get { return s.Cur; } }
    public bool Done { get { return s.Done; } }
    public int Turns = 1;         // full turns per spin; more turns show smaller errors
    public int Dots { get { return (int)Math.Round(s.Cur * Turns); } }   // for the whole spin

    public Search(double guess, bool known)
    {
        s.Cur = Clamp(guess);
        s.Step = known ? 0.05 : 1.0;
    }

    public void TooLittle() { Side(true); }
    public void TooMuch() { Side(false); }

    void Side(bool little)
    {
        history.Push(s);
        if (s.Done)   // the result didn't hold up, so an earlier answer was off: reopen nearby
        {
            s.Lo = s.Hi = 0; s.Step = 0.005 / Turns; s.Done = false;
        }
        if (little) s.Lo = s.Cur; else s.Hi = s.Cur;

        if (s.Lo > 0 && s.Hi > 0)
        {
            double width = s.Hi - s.Lo;
            s.Cur = (s.Lo + s.Hi) / 2;
            s.Done = width * Turns <= 1 || width / s.Cur <= Tolerance / Turns;
        }
        else
        {
            s.Cur = Clamp(little ? s.Lo * (1 + s.Step) : s.Hi / (1 + s.Step));
            s.Step = Math.Min(1, s.Step * 2);
        }
    }

    public void Perfect()
    {
        history.Push(s);
        s.Done = true;
    }

    public bool Undo()
    {
        if (history.Count == 0) return false;
        s = history.Pop();
        return true;
    }

    static double Clamp(double v) { return Math.Max(Min, Math.Min(Max, v)); }
}

static class Native
{
    [StructLayout(LayoutKind.Sequential)]
    public struct MOUSEINPUT { public int dx, dy; public uint data, flags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT { public uint type; public MOUSEINPUT mi; }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint SendInput(uint n, INPUT[] inputs, int size);
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")]
    public static extern bool SystemParametersInfo(uint a, uint b, int[] c, uint d);
    [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint ms);
    [DllImport("winmm.dll")] public static extern uint timeEndPeriod(uint ms);

    public static bool MoveX(int dx)
    {
        INPUT[] i = new INPUT[1];
        i[0].mi.dx = dx;
        i[0].mi.flags = 1; // MOUSEEVENTF_MOVE, relative
        return SendInput(1, i, Marshal.SizeOf(typeof(INPUT))) == 1;
    }
}

static class Spinner
{
    // Sends exactly `dots`, spread smoothly over `seconds`. Returns the dots really sent.
    public static int Spin(int dots, double seconds, Func<bool> cancelled)
    {
        int sent = 0;
        Native.timeBeginPeriod(1);
        try
        {
            Stopwatch t = Stopwatch.StartNew();
            while (sent != dots && !cancelled())
            {
                double p = Math.Min(1, t.Elapsed.TotalSeconds / seconds);
                int step = (int)Math.Round(dots * p) - sent;
                if (step != 0)
                {
                    if (!Native.MoveX(step)) throw new InvalidOperationException("Windows blocked the mouse movement.");
                    sent += step;
                }
                Thread.Sleep(1);
            }
        }
        finally { Native.timeEndPeriod(1); }
        return sent;
    }
}

class MainForm : Form
{
    static readonly Keys[] HotKeys = { Keys.F6, Keys.F7, Keys.F8, Keys.F9, Keys.F10 };
    static readonly Color Ink = Color.FromArgb(232, 234, 237), Dim = Color.FromArgb(160, 166, 175);

    Search search;
    Label big;
    internal Label status;
    internal TextBox start;
    internal CheckBox rewind;
    internal NumericUpDown turns;
    internal TrackBar speed;
    int lastTurns;
    int lastSent;         // dots of the last full spin, until it is rewound or answered
    internal volatile bool busy;
    volatile bool cancel;
    bool awaitingAnswer;
    internal bool testing;   // self-test only: the test window may hold focus

    public MainForm()
    {
        SuspendLayout();   // so DPI scaling covers every control added below
        Text = "Gyro Calibrator";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        ClientSize = new Size(500, 552);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        TopMost = true;
        BackColor = Color.FromArgb(27, 30, 36);
        ForeColor = Ink;
        Font = new Font("Segoe UI", 10);

        AddLabel("Dots per 360", 20, 14, 390, 22, 10, Dim);
        big = AddLabel("", 14, 34, 350, 72, 34, Ink);
        Button copy = AddButton("Copy", 385, 52);
        copy.Click += delegate { Clipboard.SetText(Result()); status.Text = "Copied " + Result() + "."; };

        status = AddLabel("", 20, 110, 460, 92, 11, Color.FromArgb(120, 200, 255));

        string[] help = { "Spin (press again to stop)", "Too little: stopped short of the start point",
            "Too much: went past the start point", "Perfect: landed right on it", "Undo last answer" };
        for (int i = 0; i < help.Length; i++)
        {
            AddLabel(HotKeys[i].ToString(), 20, 208 + i * 27, 45, 26, 11, Ink);
            AddLabel(help[i], 68, 208 + i * 27, 415, 26, 11, Dim);
        }
        AddLabel("Current Steam value, if you have one", 20, 358, 350, 26, 10, Dim);
        start = new TextBox();
        start.SetBounds(385, 355, 95, 26);
        Controls.Add(start);

        AddLabel("Turns per spin", 20, 394, 350, 26, 10, Dim);
        turns = new NumericUpDown();
        turns.Minimum = 1; turns.Maximum = 20; turns.Value = 1;
        turns.SetBounds(385, 391, 95, 26);
        Controls.Add(turns);

        Label speedText = AddLabel("", 20, 432, 215, 26, 10, Dim);
        speed = new TrackBar();
        speed.Minimum = -8; speed.Maximum = 8; speed.TickFrequency = 4;   // right is faster
        speed.SetBounds(240, 426, 245, 42);
        EventHandler show = delegate { speedText.Text = "Speed: " + SecondsPerTurn().ToString("0.0") + " s per turn"; };
        speed.ValueChanged += show;
        show(null, null);
        Controls.Add(speed);

        rewind = new CheckBox();
        rewind.Text = "Auto rewind the camera after I answer";
        rewind.SetBounds(22, 470, 460, 28);
        Controls.Add(rewind);
        Button reset = AddButton("Start over", 20, 506);
        reset.Click += delegate { Reset(); };
        start.TextChanged += delegate { Reset(); };
        ResumeLayout(false);
        PerformLayout();
        Reset();
    }

    Label AddLabel(string text, int x, int y, int w, int h, float size, Color c)
    {
        Label l = new Label();
        l.Text = text; l.SetBounds(x, y, w, h); l.ForeColor = c;
        l.Font = new Font("Segoe UI", size);
        Controls.Add(l);
        return l;
    }

    Button AddButton(string text, int x, int y)
    {
        Button b = new Button();
        b.Text = text; b.SetBounds(x, y, 95, 32); b.FlatStyle = FlatStyle.Flat;
        Controls.Add(b);
        return b;
    }

    // 4.8 s at the slow end, 1.2 s in the middle, 0.3 s at the fast end.
    double SecondsPerTurn() { return 1.2 * Math.Pow(2, -speed.Value / 4.0); }

    string Result() { return Math.Round(search.Value).ToString("0"); }

    void Reset()
    {
        cancel = true;
        double g;
        bool known = double.TryParse(start.Text, out g) && g >= Search.Min && g <= Search.Max;
        search = new Search(known ? g : 1000, known);
        awaitingAnswer = false;
        lastSent = 0;
        big.Text = Result();
        status.Text = "In your game, aim at something easy to recognise, keep the controller still, then press F6.";
        int[] m = new int[3];
        if (Native.SystemParametersInfo(3, 0, m, 0) && m[2] != 0)
            status.Text += "\nNote: Windows \"Enhance pointer precision\" is on and can skew some games.";
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        string failed = "";
        for (int i = 0; i < HotKeys.Length; i++)
            if (!Native.RegisterHotKey(Handle, i, 0x4000, (uint)HotKeys[i])) failed += " " + HotKeys[i];
        if (failed != "") status.Text = "Another program is using" + failed + ". Close it and restart this app.";
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        cancel = true;
        for (int i = 0; i < HotKeys.Length; i++) Native.UnregisterHotKey(Handle, i);
        base.OnFormClosing(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312) OnHotKey((int)m.WParam);
        base.WndProc(ref m);
    }

    internal void OnHotKey(int id)
    {
        if (busy) { if (id == 0) cancel = true; return; }
        if (!testing && Native.GetForegroundWindow() == Handle)
        {
            status.Text = "Click into your game first, then press the key there.";
            return;
        }
        if (id == 0) { Go(); return; }
        if (id == 4)
        {
            if (search.Undo()) Answered("Undone.");
            return;
        }
        if (!awaitingAnswer) { status.Text = "Press F6 to spin first."; return; }

        if (id == 1) { search.TooLittle(); Answered("Raised it."); }
        else if (id == 2) { search.TooMuch(); Answered("Lowered it."); }
        else { search.Perfect(); Ready(""); awaitingAnswer = true; }
    }

    void Answered(string what)
    {
        int back = rewind.Checked ? -lastSent : 0;
        lastSent = 0;
        if (back == 0) { Ready(what); return; }
        status.Text = "Rewinding...";
        MoveCamera(back, lastTurns, delegate(bool finished, string error)
        {
            Ready(what);
            if (error != null) status.Text = error;
        });
    }

    // Shows the next value and waits: only F6 starts another spin.
    void Ready(string what)
    {
        awaitingAnswer = false;
        big.Text = Result();
        if (search.Done)
        {
            status.Text = "Done! Put " + Result() + " in Steam as Dots per 360.\nTo double-check, line up and press F6.";
            System.Media.SystemSounds.Asterisk.Play();
        }
        else status.Text = what + " Line the camera up with your landmark, then press F6.";
    }

    void Go()
    {
        int n = (int)turns.Value;
        search.Turns = n;
        int dots = search.Dots;
        string what = n == 1 ? "one full turn" : n + " full turns";
        lastSent = 0;
        big.Text = Result();
        status.Text = "Spinning " + what + "...";
        MoveCamera(dots, n, delegate(bool finished, string error)
        {
            awaitingAnswer = finished;
            if (finished) { lastSent = dots; lastTurns = n; }
            if (error != null) status.Text = error;
            else if (!finished) status.Text = "Stopped. Line the camera up again and press F6.";
            else if (search.Value >= Search.Max || search.Value <= Search.Min)
                status.Text = "This is as far as I can go. Check that the game's camera reacts to a mouse, then press Start over.";
            else status.Text = "Did it make exactly " + what + "?\nF7 too little, F8 too much, F9 perfect.";
        });
    }

    // Turns the camera in the background. Spins and rewinds run at the same speed, so a game's
    // mouse acceleration affects both equally.
    void MoveCamera(int dots, int n, Action<bool, string> then)
    {
        busy = true; cancel = false; awaitingAnswer = false;
        double seconds = SecondsPerTurn() * n;
        Search mine = search;
        Thread t = new Thread(delegate()
        {
            string error = null;
            int sent = 0;
            try { sent = Spinner.Spin(dots, seconds, delegate { return cancel; }); }
            catch (Exception ex) { error = ex.Message; }
            bool finished = error == null && sent == dots;
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    busy = false;
                    if (mine == search) then(finished, error);   // else Start over was pressed
                });
            }
            catch (InvalidOperationException) { }   // window was closed mid-spin
        });
        t.IsBackground = true;
        t.Start();
    }
}

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--selftest") return SelfTest.Run(args.Length > 1 ? args[1] : "all");
        Native.SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.Run(new MainForm());
        return 0;
    }
}

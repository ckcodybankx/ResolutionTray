// SPDX-License-Identifier: 0BSD
using System;
using System.Windows.Forms;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Threading;

[assembly:System.Reflection.AssemblyVersion("1.2.0.0")]
[assembly:System.Reflection.AssemblyTitle("ResolutionTray")]
partial class ResolutionTray {
    // Win32 DISPLAYCONFIG_PATH_INFO and DISPLAYCONFIG_MODE_INFO. Explicit
    // layouts preserve the opaque timing and driver fields across calls.
    [StructLayout(LayoutKind.Explicit, Size=72)]
    struct PathInfo {
        [FieldOffset(0)] public long adapter;
        [FieldOffset(8)] public uint sourceId;
        [FieldOffset(12)] public uint source;
        [FieldOffset(20)] public long targetAdapter;
        [FieldOffset(28)] public uint targetId;
        [FieldOffset(32)] public uint target;
        [FieldOffset(40)] public uint rotation;
        [FieldOffset(44)] public uint scaling;
        [FieldOffset(48)] public uint numerator;
        [FieldOffset(52)] public uint denominator;
    }
    [StructLayout(LayoutKind.Explicit, Size=64)]
    struct ModeInfo {
        [FieldOffset(0)] public uint kind;
        // Source mode
        [FieldOffset(16)] public uint width;
        [FieldOffset(20)] public uint height;
        [FieldOffset(24)] public uint format;
        [FieldOffset(28)] public int x;
        [FieldOffset(32)] public int y;
        // Target signal (same union as source)
        [FieldOffset(32)] public uint vNum;
        [FieldOffset(36)] public uint vDen;
        [FieldOffset(40)] public uint signalWidth;
        [FieldOffset(44)] public uint signalHeight;
    }
    [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flag,out uint paths,out uint modes);
    [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flag,ref uint np,[Out] PathInfo[] p,ref uint nm,[Out] ModeInfo[] m,IntPtr topology);
    [DllImport("user32.dll")] static extern int SetDisplayConfig(uint np,[In] PathInfo[] p,uint nm,[In] ModeInfo[] m,uint flags);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    static NotifyIcon icon;
    static bool busy;
    static readonly HashSet<string> confirmed = new HashSet<string>();
    static void Note(string s) { MessageBox.Show(s,"ResolutionTray"); }

    sealed class Layout {
        const uint Active=2, Supplied=0x20, Validate=0x40, Apply=0x80;
        public uint np,nm;
        public PathInfo[] paths;
        public ModeInfo[] modes;
        public int primary=-1;
        PathInfo Primary { get { return paths[primary]; } }
        public ModeInfo Desktop { get { return modes[Primary.source]; } }
        public ModeInfo Signal { get { return modes[Primary.target]; } }
        public Layout() {
            int result=122; // Retry ERROR_INSUFFICIENT_BUFFER on a hotplug.
            for(int i=0;i<3 && result==122;i++) {
                result=GetDisplayConfigBufferSizes(Active,out np,out nm);
                if(result!=0) break;
                paths=new PathInfo[np]; modes=new ModeInfo[nm];
                result=QueryDisplayConfig(Active,ref np,paths,ref nm,modes,IntPtr.Zero);
            }
            if(result!=0) throw new InvalidOperationException("Cannot read active displays (Windows "+result+").");
            for(int i=0;i<np;i++){
                PathInfo p=paths[i];
                if(p.source>=nm || p.target>=nm || modes[p.source].kind!=1 || modes[p.target].kind!=2)
                    throw new InvalidOperationException("No complete display timing is available.");
                ModeInfo s=modes[p.source];
                if(s.x==0 && s.y==0) {
                    if(primary>=0) throw new InvalidOperationException("Mirrored primary displays are unsupported.");
                    primary=i;
                }
            }
            if(primary<0 || Signal.vNum==0 || Signal.vDen==0)
                throw new InvalidOperationException("Cannot verify the primary refresh rate.");
        }
        public Layout WithWidth(uint width) {
            Layout copy=(Layout)MemberwiseClone();
            copy.paths=(PathInfo[])paths.Clone();
            copy.modes=(ModeInfo[])modes.Clone();
            copy.modes[Primary.source].width=width;
            copy.modes[Primary.source].height=1080;
            // A 1:1 desktop cannot use identity scaling at a smaller width.
            // Request full-panel stretching only for that temporary mode.
            if(width==1440 && Signal.signalWidth==1920 && Primary.scaling==1)
                copy.paths[primary].scaling=3;
            return copy;
        }
        public int Send(bool validate) {
            // Do not save changes or let Windows substitute a different timing.
            return SetDisplayConfig(np,paths,nm,modes,Supplied|(validate?Validate:Apply));
        }
        static bool Rate(uint a,uint b,uint c,uint d) {
            if(b==0 || d==0) return a==c && b==d;
            return (ulong)a*d==(ulong)c*b;
        }
        public bool Matches(Layout actual) {
            if(np!=actual.np) return false;
            for(int i=0;i<np;i++) {
                PathInfo p=paths[i], q=actual.paths[i];
                ModeInfo a=modes[p.source], b=actual.modes[q.source];
                ModeInfo t=modes[p.target], u=actual.modes[q.target];
                if(p.adapter!=q.adapter || p.targetAdapter!=q.targetAdapter || p.targetId!=q.targetId ||
                   p.sourceId!=q.sourceId || p.rotation!=q.rotation ||
                   a.width!=b.width || a.height!=b.height || a.x!=b.x || a.y!=b.y || a.format!=b.format ||
                   t.signalWidth!=u.signalWidth || t.signalHeight!=u.signalHeight ||
                   !Rate(t.vNum,t.vDen,u.vNum,u.vDen) || !Rate(p.numerator,p.denominator,q.numerator,q.denominator))
                    return false;
                if(p.scaling!=q.scaling && (i!=primary || b.width!=u.signalWidth || b.height!=u.signalHeight))
                    return false;
            }
            return true;
        }
        public bool Current() {
            try { return Matches(new Layout()); }
            catch(InvalidOperationException) { return false; }
        }
        public string Describe() {
            return Desktop.width+" x "+Desktop.height+" at "+((double)Signal.vNum/Signal.vDen).ToString("0.###")+" Hz";
        }
        public string Key() {
            return Primary.adapter+"/"+Primary.targetId+"/"+Primary.sourceId+"/"+Desktop.format+"/"+Describe();
        }
        public bool Restore() {
            for(int i=0;i<3;i++) {
                if(Current()) return true;
                if(Send(true)==0) Send(false);
                Thread.Sleep(400);
            }
            return Current();
        }
    }

    static bool Confirm(string name) {
        using(Form f=new Form())
        using(System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer()) {
            f.Text="ResolutionTray"; f.ClientSize=new Size(380,112);
            f.StartPosition=FormStartPosition.Manual;
            f.Location=new Point((Screen.PrimaryScreen.Bounds.Width-f.Width)/2,(Screen.PrimaryScreen.Bounds.Height-f.Height)/2); f.FormBorderStyle=FormBorderStyle.FixedDialog; f.TopMost=true;
            f.MaximizeBox=false; f.MinimizeBox=false;
            Label info=new Label(); info.SetBounds(16,16,350,44);
            info.Text="Keep "+name+"?\r\nRestoring previous settings in 15 seconds.";
            Button keep=new Button(); keep.SetBounds(18,66,158,32);
            keep.Text="Keep"; keep.DialogResult=DialogResult.OK;
            Button revert=new Button(); revert.SetBounds(196,66,158,32);
            revert.Text="Revert"; revert.DialogResult=DialogResult.Cancel;
            f.Controls.AddRange(new Control[]{info,keep,revert});
            f.CancelButton=revert;
            int seconds=15; timer.Interval=1000;
            timer.Tick+=delegate {
                if (--seconds<=0) f.DialogResult=DialogResult.Cancel;
                else info.Text="Keep "+name+"?\r\nRestoring previous settings in "+seconds+" seconds.";
            };
            timer.Start();
            return f.ShowDialog()==DialogResult.OK;
        }
    }
    static void Populate(ContextMenuStrip menu) {
        menu.Items.Clear();
        try {
            Layout current = new Layout();
        string mainDevice = Screen.PrimaryScreen == null ? null : Screen.PrimaryScreen.DeviceName; string mainName = mainDevice == null ? "Unknown" : (MonitorName(mainDevice) ?? mainDevice.Substring(mainDevice.LastIndexOf('\\')+1)); ToolStripItem header = menu.Items.Add("Main monitor: " + mainName + " - " + current.Describe());
            header.Enabled = false;
            AddModes(menu, 1920, current);
            AddModes(menu, 1440, current);
            AddOtherMonitors(menu);
        } catch (Exception ex) {
            menu.Items.Clear();
            ToolStripItem error = menu.Items.Add("Unavailable: " + ex.Message);
            error.Enabled = false;
        }
        menu.Items.Add(new ToolStripSeparator());
        AddStartupOption(menu);
        menu.Items.Add("Exit", null, delegate { if (!busy) Application.ExitThread(); });
    }
    [STAThread]
    static void Main() {
        bool first;
        using (Mutex mutex = new Mutex(true, "Local\\ResolutionTray1080Switch", out first)) {
            if (!first) { Note("Already running. Look beside the clock or under the hidden icons arrow."); return; }
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            using (icon = new NotifyIcon())
            using (ContextMenuStrip menu = new ContextMenuStrip()) {
                icon.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                icon.Text = "ResolutionTray | Select a mode";
                menu.Opening += delegate(object sender, System.ComponentModel.CancelEventArgs e) { Populate(menu); e.Cancel = false; };
                icon.ContextMenuStrip = menu;
                icon.MouseClick += delegate(object sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left && !busy) menu.Show(Cursor.Position); };
                icon.Visible = true;
                icon.ShowBalloonTip(5000, "ResolutionTray", "Click to select a resolution and refresh rate.", ToolTipIcon.Info);
                Application.Run();
                icon.Visible = false;
            }
        }
    }
}


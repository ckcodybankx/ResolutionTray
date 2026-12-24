using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Threading;

partial class ResolutionTray {
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    struct DevMode {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string name;
        public ushort spec, driver, size, extra;
        public uint fields;
        public int x, y;
        public uint orientation, fixedOutput;
        public short color, duplex, yres, tt, collate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string form;
        public ushort logPixels;
        public uint bpp, width, height, flags, hz, icm, intent, media, dither, r1, r2, panw, panh;
    }
    [DllImport("user32.dll", CharSet=CharSet.Unicode)]
    static extern bool EnumDisplaySettingsEx(string device, int index, ref DevMode mode, uint flags);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)]
    static extern int ChangeDisplaySettingsEx(string device, ref DevMode mode, IntPtr hwnd, uint flags, IntPtr param);
    static Layout savedNative;

    static bool SameRate(uint a, uint b, uint c, uint d) {
        return b != 0 && d != 0 && (ulong)a*d == (ulong)c*b;
    }
    static bool SameOthers(Layout a, Layout b) {
        if (a.np != b.np || a.primary != b.primary) return false;
        for (int i=0; i<a.np; i++) {
            PathInfo p=a.paths[i], q=b.paths[i];
            if (p.adapter!=q.adapter || p.targetAdapter!=q.targetAdapter || p.targetId!=q.targetId || p.sourceId!=q.sourceId || p.rotation!=q.rotation) return false;
            ModeInfo s=a.modes[p.source], t=b.modes[q.source];
            if (s.x!=t.x || s.y!=t.y || s.format!=t.format) return false;
            if (i==a.primary) continue;
            ModeInfo u=a.modes[p.target], v=b.modes[q.target];
            if (s.width!=t.width || s.height!=t.height || u.signalWidth!=v.signalWidth || u.signalHeight!=v.signalHeight || !SameRate(u.vNum,u.vDen,v.vNum,v.vDen) || !SameRate(p.numerator,p.denominator,q.numerator,q.denominator) || p.scaling!=q.scaling) return false;
        }
        return true;
    }
    static bool CustomCurrent(Layout before, uint width, uint hz, out Layout actual) {
        actual=new Layout();
        return SameOthers(before,actual) && actual.Desktop.width==width && actual.Desktop.height==1080 && (actual.Signal.signalWidth==width || actual.Signal.signalWidth==before.Signal.signalWidth) && actual.Signal.signalHeight==1080 && actual.Signal.vDen!=0 && CurrentNominal()==hz && Math.Abs((double)actual.Signal.vNum/actual.Signal.vDen-hz)<1.1;
    }
    // Enumerate driver-reported progressive 32-bit modes for the requested width.
    static System.Collections.Generic.List<DevMode> Modes(uint width) {
        var modes = new System.Collections.Generic.List<DevMode>();
        string device = Screen.PrimaryScreen.DeviceName;
        for (int pass = 0; pass < 2; pass++) {
            for (int i = 0; ; i++) {
                DevMode m = new DevMode();
                m.size = (ushort)Marshal.SizeOf(typeof(DevMode));
                if (!EnumDisplaySettingsEx(device, i, ref m, pass == 0 ? 0u : 2u)) break;
                if (m.width != width || m.height != 1080 || m.bpp != 32 || m.flags != 0 || m.hz <= 1) continue;
                m.fields = 0x5c0000; m.extra = 0;
                bool duplicate = false;
                foreach (DevMode existing in modes) if (existing.hz == m.hz) duplicate = true;
                if (!duplicate && ChangeDisplaySettingsEx(device, ref m, IntPtr.Zero, 2, IntPtr.Zero) == 0) modes.Add(m);
            }
        }
        modes.Sort(delegate(DevMode a, DevMode b) { return a.hz.CompareTo(b.hz); });
        return modes;
    }
    static void AddModes(ContextMenuStrip menu, uint width, Layout current) {
        ToolStripMenuItem group = new ToolStripMenuItem(width + " x 1080");
        foreach (DevMode candidate in Modes(width)) {
            DevMode mode = candidate;
            ToolStripMenuItem item = new ToolStripMenuItem(mode.hz + " Hz");
            item.Checked = current.Desktop.width == width && current.Desktop.height == 1080 && CurrentNominal() == mode.hz;
            item.Click += delegate { SwitchSelected(mode); };
            group.DropDownItems.Add(item);
        }
        if (group.DropDownItems.Count == 0) {
            ToolStripItem empty = group.DropDownItems.Add("No validated modes");
            empty.Enabled = false;
        }
        menu.Items.Add(group);
    }
    static uint CurrentNominal() {
        DevMode m = new DevMode();
        m.size = (ushort)Marshal.SizeOf(typeof(DevMode));
        return EnumDisplaySettingsEx(Screen.PrimaryScreen.DeviceName, -1, ref m, 0) ? m.hz : 0;
    }
    static void SwitchSelected(DevMode selected) {
        if (busy) return;
        busy = true;
        try {
            Layout before = new Layout();
            if (before.Desktop.width == selected.width && before.Desktop.height == selected.height && CurrentNominal() == selected.hz) return;
            if (before.Send(true) != 0 || !before.Current()) {
                Note("Cannot validate the original display configuration. Nothing changed.");
                return;
            }
            string device = Screen.PrimaryScreen.DeviceName;
            if (ChangeDisplaySettingsEx(device, ref selected, IntPtr.Zero, 2, IntPtr.Zero) != 0) {
                Note("Windows no longer validates this mode. Nothing changed.");
                return;
            }
            bool accepted = false;
            string failure = null;
            try {
                int result = ChangeDisplaySettingsEx(device, ref selected, IntPtr.Zero, 0, IntPtr.Zero);
                Thread.Sleep(400);
                Layout actual;
                if (result != 0) failure = "Windows rejected the mode (code " + result + ").";
                else if (!CustomCurrent(before, selected.width, selected.hz, out actual))
                    failure = "Windows did not verify the selected mode or changed another display.";
                else if (Confirm(actual.Describe())) {
                    accepted = CustomCurrent(before, selected.width, selected.hz, out actual);
                    if (!accepted) failure = "The display changed during confirmation.";
                }
            } catch (Exception ex) {
                failure = "Could not verify the display: " + ex.Message;
            } finally {
                if (!accepted && !before.Restore()) failure = "Restore failed. Use Windows Display settings to select " + before.Describe() + ". " + failure;
            }
            if (failure != null) Note(failure);
        } catch (InvalidOperationException ex) {
            Note(ex.Message);
        } finally {
            busy = false;
        }
    }
    // Map GDI device names to active DisplayConfig paths.
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode, Pack=4)]
    struct SourceDeviceName {
        public uint type, size;
        public long adapter;
        public uint id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string name;
    }
    [DllImport("user32.dll", CharSet=CharSet.Unicode)]
    static extern int DisplayConfigGetDeviceInfo(ref SourceDeviceName request);
    static int PathFor(Layout layout, string device) {
        int found = -1;
        for (int i=0; i<layout.np; i++) {
            PathInfo p = layout.paths[i];
            SourceDeviceName n = new SourceDeviceName();
            n.type = 1; n.size = (uint)Marshal.SizeOf(typeof(SourceDeviceName));
            n.adapter = p.adapter; n.id = p.sourceId;
            if (DisplayConfigGetDeviceInfo(ref n) != 0)
                throw new InvalidOperationException("Cannot identify a display.");
            if (!String.Equals(n.name, device, StringComparison.OrdinalIgnoreCase)) continue;
            if (found >= 0) throw new InvalidOperationException("Mirrored displays are unsupported.");
            found = i;
        }
        if (found < 0) throw new InvalidOperationException("Display is no longer connected.");
        return found;
    }
    static bool SameExcept(Layout a, Layout b, int target) {
        if (a.np != b.np || a.primary != b.primary) return false;
        for (int i=0; i<a.np; i++) {
            PathInfo p=a.paths[i], q=b.paths[i];
            if (p.adapter!=q.adapter || p.sourceId!=q.sourceId || p.targetAdapter!=q.targetAdapter || p.targetId!=q.targetId || p.rotation!=q.rotation) return false;
            ModeInfo s=a.modes[p.source], t=b.modes[q.source];
            if (s.format!=t.format || (i!=target && (s.x!=t.x || s.y!=t.y))) return false;
            if (i==target) continue;
            ModeInfo u=a.modes[p.target], v=b.modes[q.target];
            if (s.width!=t.width || s.height!=t.height || u.signalWidth!=v.signalWidth || u.signalHeight!=v.signalHeight || !SameRate(u.vNum,u.vDen,v.vNum,v.vDen) || !SameRate(p.numerator,p.denominator,q.numerator,q.denominator) || p.scaling!=q.scaling) return false;
        }
        return true;
    }
    static DevMode CurrentMode(string device) {
        DevMode m=new DevMode(); m.size=(ushort)Marshal.SizeOf(typeof(DevMode));
        if (!EnumDisplaySettingsEx(device,-1,ref m,0)) throw new InvalidOperationException("Cannot read display mode.");
        return m;
    }
    static bool OtherCurrent(Layout before, string device, DevMode wanted, out Layout actual) {
        actual=new Layout();
        int i=PathFor(before,device), j=PathFor(actual,device);
        if (i!=j || i==before.primary || !SameExcept(before,actual,i)) return false;
        PathInfo p=actual.paths[i];
        ModeInfo d=actual.modes[p.source], signal=actual.modes[p.target], oldSignal=before.modes[before.paths[i].target];
        bool signalOK=(signal.signalWidth==wanted.width && signal.signalHeight==wanted.height) || (signal.signalWidth==oldSignal.signalWidth && signal.signalHeight==oldSignal.signalHeight);
        return d.width==wanted.width && d.height==wanted.height && signalOK && signal.vDen!=0 && Math.Abs((double)signal.vNum/signal.vDen-wanted.hz)<0.5;
    }
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode, Pack=4)]
    struct TargetDeviceName {
        public int type;
        public uint size;
        public long adapter;
        public uint id, flags, outputTechnology;
        public ushort edidManufacturerId, edidProductCodeId;
        public uint connectorInstance;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=64)] public string name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=128)] public string path;
    }
    [DllImport("user32.dll", EntryPoint="DisplayConfigGetDeviceInfo", CharSet=CharSet.Unicode)]
    static extern int GetTargetDeviceName(ref TargetDeviceName request);
    static string MonitorName(string device) {
        try {
            Layout layout=new Layout();
            PathInfo p=layout.paths[PathFor(layout,device)];
            TargetDeviceName n=new TargetDeviceName();
            n.type=2; n.size=(uint)Marshal.SizeOf(typeof(TargetDeviceName));
            n.adapter=p.targetAdapter; n.id=p.targetId;
            if (GetTargetDeviceName(ref n)==0 && !String.IsNullOrWhiteSpace(n.name)) return n.name.Trim();
        } catch { }
        return null;
    }
    static void AddOtherMonitors(ContextMenuStrip menu) {
        foreach (Screen screen in Screen.AllScreens) {
            if (screen.Primary) continue;
            string device=screen.DeviceName;
            string side=screen.Bounds.X<0 ? "left of main" : (screen.Bounds.X>0 ? "right of main" : "other");
            string name=MonitorName(device) ?? device.Substring(device.LastIndexOf('\\')+1);
            ToolStripMenuItem root=new ToolStripMenuItem("Other monitor: "+name+" ("+side+")");
            root.DropDownItems.Add("Loading...");
            root.DropDownOpening+=delegate { FillOther(root,device); };
            menu.Items.Add(root);
        }
    }
    static void FillOther(ToolStripMenuItem root, string device) {
        root.DropDownItems.Clear();
        try {
            Layout snapshot=new Layout();
            int index=PathFor(snapshot,device);
            if (index==snapshot.primary) throw new InvalidOperationException("This is now the main monitor.");
            PathInfo identity=snapshot.paths[index];
            DevMode current=CurrentMode(device);
	ModeInfo currentSignal=snapshot.modes[identity.target]; if (currentSignal.vDen!=0) current.hz=(uint)Math.Round((double)currentSignal.vNum/currentSignal.vDen, MidpointRounding.AwayFromZero);
            System.Collections.Generic.List<DevMode> modes=new System.Collections.Generic.List<DevMode>();
            for (int pass=0; pass<2; pass++) {
                for (int i=0;;i++) {
                    DevMode m=new DevMode(); m.size=(ushort)Marshal.SizeOf(typeof(DevMode));
                    if (!EnumDisplaySettingsEx(device,i,ref m,pass==0 ? 0u : 2u)) break;
                    if (m.width==0 || m.height==0 || m.bpp!=32 || m.flags!=0 || m.hz<=1) continue;
                    m.fields=0x5c0000; m.extra=0;
                    bool duplicate=false;
                    foreach (DevMode e in modes)
                        if (e.width==m.width && e.height==m.height && e.hz==m.hz) duplicate=true;
                    if (!duplicate && ChangeDisplaySettingsEx(device,ref m,IntPtr.Zero,2,IntPtr.Zero)==0) modes.Add(m);
                }
            }
            modes.Sort(delegate(DevMode a, DevMode b) {
                int c=b.width.CompareTo(a.width);
                if (c==0) c=b.height.CompareTo(a.height);
                if (c==0) c=a.hz.CompareTo(b.hz);
                return c;
            });
            ToolStripItem header=root.DropDownItems.Add("Current: "+current.width+" x "+current.height+" at "+current.hz+" Hz");
            header.Enabled=false;
            ToolStripMenuItem group=null;
            uint w=0, h=0;
            foreach (DevMode candidate in modes) {
                DevMode mode=candidate;
                if (group==null || mode.width!=w || mode.height!=h) {
                    w=mode.width; h=mode.height;
                    group=new ToolStripMenuItem(w+" x "+h);
                    root.DropDownItems.Add(group);
                }
                ToolStripMenuItem item=new ToolStripMenuItem(mode.hz+" Hz");
                item.Checked=current.width==mode.width && current.height==mode.height && current.hz==mode.hz;
                item.Click+=delegate { SwitchOther(device,mode,identity); };
                group.DropDownItems.Add(item);
            }
            if (modes.Count==0) {
                ToolStripItem empty=root.DropDownItems.Add("No validated modes"); empty.Enabled=false;
            }
        } catch (Exception ex) {
            root.DropDownItems.Clear();
            ToolStripItem error=root.DropDownItems.Add("Unavailable: "+ex.Message); error.Enabled=false;
        }
    }
    static void SwitchOther(string device, DevMode selected, PathInfo expected) {
        if (busy) return;
        busy=true;
        try {
            Layout before=new Layout();
            int i=PathFor(before,device);
            PathInfo p=before.paths[i];
            if (i==before.primary || p.adapter!=expected.adapter || p.sourceId!=expected.sourceId || p.targetAdapter!=expected.targetAdapter || p.targetId!=expected.targetId || p.rotation!=expected.rotation)
                throw new InvalidOperationException("Display changed. Open the menu again.");
            DevMode old=CurrentMode(device);
            if (old.width==selected.width && old.height==selected.height && before.modes[p.target].vDen!=0 && Math.Abs((double)before.modes[p.target].vNum/before.modes[p.target].vDen-selected.hz)<0.5) return;
            if (before.Send(true)!=0 || !before.Current()) {
                Note("Cannot validate the original display configuration. Nothing changed.");
                return;
            }
            if (ChangeDisplaySettingsEx(device,ref selected,IntPtr.Zero,2,IntPtr.Zero)!=0) {
                Note("Windows no longer validates this mode. Nothing changed.");
                return;
            }
            bool accepted=false;
            string failure=null;
            try {
                int result=ChangeDisplaySettingsEx(device,ref selected,IntPtr.Zero,0,IntPtr.Zero);
                Thread.Sleep(400);
                Layout actual;
                if (result!=0) failure="Windows rejected the mode (code " + result + ").";
                else if (!OtherCurrent(before,device,selected,out actual))
                    failure="Windows did not verify the selected mode or changed another display.";
                else if (Confirm(device + ": " + selected.width + " x " + selected.height + " at " + selected.hz + " Hz")) {
                    accepted=OtherCurrent(before,device,selected,out actual);
                    if (!accepted) failure="The display changed during confirmation.";
                }
            } catch (Exception ex) {
                failure="Could not verify the display: " + ex.Message;
            } finally {
                if (!accepted && !before.Restore()) failure="Restore failed. Use Windows Display settings. " + failure;
            }
            if (failure!=null) Note(failure);
        } catch (InvalidOperationException ex) {
            Note(ex.Message);
        } finally {
            busy=false;
        }
    }
}

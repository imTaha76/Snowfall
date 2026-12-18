using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Threading;
using F = System.Windows.Forms;

class Snowfall : Window {
    struct Box { public int left, top, right, bottom; }
    delegate bool Visitor(IntPtr id, IntPtr arg);
    [DllImport("user32")] static extern bool EnumWindows(Visitor fn, IntPtr arg);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr id);
    [DllImport("user32")] static extern bool IsIconic(IntPtr id);
    [DllImport("user32")] static extern int GetWindowLong(IntPtr id,int key);
    [DllImport("user32")] static extern int SetWindowLong(IntPtr id,int key,int value);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr id,int key,out Box b,int size);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr id,int key,out int flag,int size);

    [DllImport("user32",CharSet=CharSet.Unicode)]
    static extern int GetClassName(IntPtr id,System.Text.StringBuilder name,int count);
    class Fragment { public double x,y,vx,vy,size,age; }
    List<Fragment> debris=new List<Fragment>();
    bool interactive=true, avalanche=true, taskbar=true;
    class Roof {
        public bool bar;
        int direction, turns, extreme;
        double lastStroke, lastMove;
        public double Motion(int left,int top,double now) {
            if(width==0 || bar) { extreme=left; lastMove=now; return 0; }
            double elapsed=now-lastMove;
            lastMove=now;
            if(elapsed>.3 || Math.Abs(left-x)>600 || Math.Abs(top-y)>500) {
                direction=turns=0; extreme=left;
                return 0;
            }
            if(now-lastStroke>.42) {direction=turns=0; extreme=x;}
            int delta=left-extreme;
            if(direction*delta>0) extreme=left;
            else if(Math.Abs(delta)>=32) {
                if(direction!=0) turns++;
                direction=Math.Sign(delta); extreme=left; lastStroke=now;
                if(turns>=2) { turns=direction=0; return 1; }
            }
            double speed=Math.Sqrt((double)(left-x)*(left-x)+(double)(top-y)*(top-y))/Math.Max(.025,elapsed);
            return speed>850 ? .22 : 0;
        }
        public int x,y,width;
        public double[] depth = new double[0];
        public bool[] exposed;
        public void Deposit(int i) {
            for(int j=Math.Max(0,i-3); j<=Math.Min(i+3,depth.Length-1); j++)
                {
                // Wind leaves hollows between deeper, rounded drifts.
                double t=j+width%79;
                double cap=11+5*Math.Sin(t*.19)+3*Math.Sin(t*.37)+2*Math.Sin(t*.087)+1.2*Math.Sin(t*.81);
                double edge=Math.Min(j,depth.Length-1-j);
                cap=Math.Max(1.2,cap)*Math.Min(1,edge/6.0);
                depth[j]=Math.Min(cap,depth[j]+(4-Math.Abs(i-j))*.42*(1-depth[j]/Math.Max(1,cap)));
            }
        }
    }
    class Flake { public double x,y,speed,r,phase; public Brush ink; }
    Dictionary<IntPtr,Roof> roofs = new Dictionary<IntPtr,Roof>();
    List<Flake> flakes = new List<Flake>();
    Random random = new Random();
    DispatcherTimer timer = new DispatcherTimer();
    System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
    F.NotifyIcon tray;
    IntPtr handle;
    int density=180,frame;
    double scale, last;
    bool settle=true;
    static Brush Ice(byte alpha) {
        var brush=new SolidColorBrush(Color.FromArgb(alpha,237,248,255));
        brush.Freeze(); return brush;
    }
    Brush bank=Ice(212);
    Brush frost=new LinearGradientBrush(new GradientStopCollection {
        new GradientStop(Colors.White,0),
        new GradientStop(Color.FromRgb(238,248,255),.62),
        new GradientStop(Color.FromArgb(205,163,198,232),1)
    },90);
    Snowfall() {
        WindowStyle=WindowStyle.None; ResizeMode=ResizeMode.NoResize;
        AllowsTransparency=true; Background=Brushes.Transparent;
        ShowActivated=false; ShowInTaskbar=false; Topmost=true; Focusable=false;
        SourceInitialized+=delegate {
            handle=new WindowInteropHelper(this).Handle;
            SetWindowLong(handle,-20,GetWindowLong(handle,-20)|0x080000A0);
            scale=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
            var screen=F.SystemInformation.VirtualScreen;
            Left=screen.Left/scale; Top=screen.Top/scale;
            Width=screen.Width/scale; Height=screen.Height/scale;
            Populate();
        };
        var menu=new F.ContextMenuStrip();
        var pause=menu.Items.Add("Pause");
        pause.Click+=delegate {
            if(timer.IsEnabled){timer.Stop(); Hide(); pause.Text="Resume";}
            else {Show(); last=clock.Elapsed.TotalSeconds; frame=0; timer.Start(); pause.Text="Pause";}
        };
        var intensity=new F.ToolStripMenuItem("Snowfall");
        menu.Items.Add(intensity);
        foreach(int n in new[]{80,180,360}) {
            int count=n;
            var option=new F.ToolStripMenuItem(n==80?"Light":n==180?"Steady":"Heavy");
            option.Checked=n==density;
            intensity.DropDownItems.Add(option);
            option.Click+=delegate {
                foreach(F.ToolStripMenuItem item in intensity.DropDownItems) item.Checked=item==option;
                density=count; Populate();
            };
        }
        var stack=new F.ToolStripMenuItem("Collect on windows"){Checked=true,CheckOnClick=true};
        stack.Click+=delegate {settle=stack.Checked; roofs.Clear(); debris.Clear();};
        menu.Items.Add(stack);
        var shake=new F.ToolStripMenuItem("Shake and avalanches"){Checked=true,CheckOnClick=true};
        shake.Click+=delegate {avalanche=shake.Checked;};
        menu.Items.Add(shake);
        var mouse=new F.ToolStripMenuItem("Cursor breeze"){Checked=true,CheckOnClick=true};
        mouse.Click+=delegate {interactive=mouse.Checked;};
        menu.Items.Add(mouse);
        var bars=new F.ToolStripMenuItem("Collect on taskbar"){Checked=true,CheckOnClick=true};
        bars.Click+=delegate {taskbar=bars.Checked;};
        menu.Items.Add(bars);
        menu.Items.Add("Clear snow",null,delegate { roofs.Clear(); debris.Clear(); });
        menu.Items.Add("Exit",null,delegate {Close();});
        tray=new F.NotifyIcon {Icon=System.Drawing.Icon.ExtractAssociatedIcon(F.Application.ExecutablePath),Text="Snowfall",ContextMenuStrip=menu,Visible=true};
        Closed+=delegate {timer.Stop(); tray.Icon.Dispose(); tray.Dispose(); menu.Dispose();};
        timer.Interval=TimeSpan.FromMilliseconds(32); timer.Tick+=Tick; timer.Start();
    }
    void Populate() {
        flakes.Clear();
        for(int i=0;i<Width*Height*density/1000000;i++) {
            double z=random.NextDouble();
            var f=new Flake{x=random.NextDouble()*Width,y=random.NextDouble()*Height,
                phase=random.NextDouble()*6.28,r=.48+1.32*z*z,speed=30+76*z,ink=Ice((byte)(65+148*z))};
            if(z>.95) {
                var blur=new RadialGradientBrush(Color.FromArgb(78,240,249,255),Color.FromArgb(0,240,249,255));
                blur.Freeze(); f.ink=blur; f.r=5+random.NextDouble()*5;
            }
            flakes.Add(f);
        }
    }
    void Shed(Roof r,double fraction,double kick) {
        for(int i=0;i<r.depth.Length;i++){
            double amount=r.depth[i]*fraction;
            r.depth[i]-=amount;
            if(!r.exposed[i] || amount<=0 || debris.Count>=1400) continue;
            int count=(int)(amount*.52+random.NextDouble());
            for(int j=0;j<count && debris.Count<1400;j++)
                debris.Add(new Fragment {
                    x=(r.x+i*4+random.NextDouble()*4)/scale-Left,
                    y=(r.y-r.depth[i]-random.NextDouble()*amount)/scale-Top,
                    vx=kick+random.NextDouble()*140-70, vy=-random.NextDouble()*115,
                    size=.8+random.NextDouble()*1.8
                });
        }
    }
    void Scan() {
        double now=clock.Elapsed.TotalSeconds;
        var next=new Dictionary<IntPtr,Roof>();
        var above=new List<Box>();
        EnumWindows(delegate(IntPtr id,IntPtr arg){
            Box b; int hidden;
            if(id==handle || !IsWindowVisible(id) || IsIconic(id) ||
                (GetWindowLong(id,-20)&0x20)!=0 ||
                (DwmGetWindowAttribute(id,14,out hidden,4)==0 && hidden!=0) ||
                DwmGetWindowAttribute(id,9,out b,16)!=0) return true;
            int w=b.right-b.left;
            var name=new System.Text.StringBuilder(128);
            GetClassName(id,name,128);
            bool bar=name.ToString()=="Shell_TrayWnd" || name.ToString()=="Shell_SecondaryTrayWnd";
            if(w>=100 && w<=65536 && b.bottom-b.top>=(bar?24:50) && b.top>Top*scale &&
                b.top<(Top+Height)*scale && (bar ? taskbar && w>b.bottom-b.top : (GetWindowLong(id,-20)&128)==0)) {
                Roof r;
                if(!roofs.TryGetValue(id,out r)) r=new Roof();
                r.bar=bar;
                double loss=r.Motion(b.left,b.top,now);
                if(avalanche && loss>0) Shed(r,loss,Math.Max(-180,Math.Min(180,(b.left-r.x)*1.4)));
                r.x=b.left; r.y=b.top; r.width=w;
                Array.Resize(ref r.depth,w/4);
                r.exposed=new bool[r.depth.Length];
                for(int i=0;i<r.depth.Length;i++){
                    int x=r.x+i*4+2;
                    r.exposed[i]=true;
                    foreach(Box a in above)
                        if(x>=a.left && x<a.right && a.top<=b.top && a.bottom>b.top-17){
                            r.exposed[i]=false; break;
                        }
                }
                next[id]=r;
            }
            above.Add(b); return true;
        },IntPtr.Zero);
        if(avalanche) foreach(var pair in roofs)
            if(!next.ContainsKey(pair.Key) && !pair.Value.bar) Shed(pair.Value,1,0);
        roofs=next;
    }
    void Tick(object sender,EventArgs args) {
        if(settle && frame++%2==0) Scan();
        double t=clock.Elapsed.TotalSeconds, dt=Math.Min(.08,t-last); last=t;
        double wind=13*Math.Sin(t*.42)+7*Math.Sin(t*.87);
        var cursor=F.Cursor.Position;
        double mx=cursor.X/scale-Left, my=cursor.Y/scale-Top;
        for(int j=debris.Count-1;j>=0;j--){
            var d=debris[j];
            d.age+=dt; d.vy+=780*dt; d.vx*=Math.Exp(-1.6*dt);
            d.x+=d.vx*dt; d.y+=d.vy*dt;
            if(d.y>Height+5 || d.age>2.5) debris.RemoveAt(j);
        }
        foreach(var f in flakes){
            double dx=f.x-mx,dy=f.y-my;
            if(interactive && dx*dx+dy*dy<8100){
                double distance=Math.Sqrt(dx*dx+dy*dy);
                double force=dt*320*(1-distance/90)/Math.Max(1,distance);
                f.x+=dx*force; f.y+=dy*force;
            }
            double before=f.y;
            f.x+=dt*(wind+17*Math.Sin(t*1.4+f.phase));
            f.y+=dt*f.speed;
            if(f.x<0) f.x+=Width;
            if(f.x>=Width) f.x-=Width;
            foreach(var r in roofs.Values){
                int i=(int)Math.Floor(((f.x+Left)*scale-r.x)/4);
                if(i<0 || i>=r.depth.Length || !r.exposed[i]) continue;
                double limit=(r.y-r.depth[i])/scale-Top;
                if(before<=limit && f.y>=limit){r.Deposit(i); f.y=Height+12; break;}
            }
            if(f.y>Height+10){ f.y=-10; f.x=random.NextDouble()*Width; }
        }
        InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc) {
        base.OnRender(dc);
        foreach(var r in roofs.Values)
        {
            double y=r.y/scale-Top, step=4/scale;
            var shape=new StreamGeometry();
            using(var path=shape.Open()){
                int i=0;
                while(i<r.depth.Length){
                    if(!r.exposed[i] || r.depth[i]<=0){i++;continue;}
                    double x=(r.x+i*4)/scale-Left;
                    path.BeginFigure(new Point(x,y),true,true);
                    double prev=0;
                    while(i<r.depth.Length && r.exposed[i] && r.depth[i]>0){
                        double h=r.depth[i++]/scale;
                        path.QuadraticBezierTo(new Point(x,y-prev),new Point(x+step*.5,y-(prev+h)*.5),true,true);
                        prev=h; x+=step;
                    }
                    path.QuadraticBezierTo(new Point(x,y-prev),new Point(x,y),true,true);
                }
            }
            shape.Freeze();
            dc.DrawGeometry(frost,null,shape);
        }
        foreach(var d in debris)
            dc.DrawEllipse(bank,null,new Point(d.x,d.y),d.size,d.size*.83);
        foreach(var f in flakes) dc.DrawEllipse(f.ink,null,new Point(f.x,f.y),f.r,f.r);
    }
    [STAThread] static int Main(string[] args) {
        bool first;
        using(var mutex=new System.Threading.Mutex(true,"Local\\SnowfallDesktopOverlay"+(args.Length>0 && args[0]=="--test" ? "Test":""),out first)){
            if(!first) return args.Length>0 ? 2 : 0;
            var app=new Application();
            var window=new Snowfall();
            if(args.Length>0 && args[0]=="--test"){
                var test=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
                test.Tick+=delegate {
                    var r=new Roof{depth=new double[20]};
                    for(int i=0;i<100;i++) r.Deposit(9);
                    r.width=80; r.exposed=new bool[20]; r.exposed[9]=true;
                    bool ok=r.Motion(5,0,.08)==0;
                    r.x=5; r.Motion(65,0,.16); r.x=65; r.Motion(-5,0,.24); r.x=-5;
                    ok &= r.Motion(65,0,.32)==1;
                    double peak=r.depth[9];
                    window.debris.Clear(); window.Shed(r,1,0);
                    ok &= r.depth[9]==0 && window.debris.Count>0;
                    if(!ok || window.frame<2 || window.flakes.Count==0 || peak<10 || peak>23 || r.depth[4]!=0)
                        app.Shutdown(1);
                    else app.Shutdown(0);
                }; test.Start();
            }
            return app.Run(window);
        }
    }
}

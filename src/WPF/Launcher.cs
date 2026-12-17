using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shell;
using Forms = System.Windows.Forms;

namespace SixLauncher
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            try
            {
                Localization.Use(null);
                using (var mutex = new Mutex(false, @"Local\SixLauncher.Launcher"))
                {
                    bool acquired;
                    try { acquired = mutex.WaitOne(0); }
                    catch (AbandonedMutexException) { acquired = true; }
                    if (!acquired)
                    {
                        MessageBox.Show(Localization.T("app.alreadyOpen"), "SixLauncher");
                        return;
                    }
                    try
                    {
                        var app = new Application();
                        var root = LarpPackage.FindRoot(AppDomain.CurrentDomain.BaseDirectory);
                        app.Run(new Launcher(new LarpPackage(root)).View);
                    }
                    finally { mutex.ReleaseMutex(); }
                }
            }
            catch (Exception error)
            {
                MessageBox.Show(Localization.Format("app.openFailed", error.Message),
                    "SixLauncher", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    internal sealed partial class Launcher
    {
        private readonly SprintStore store;
        private readonly EngineCatalog catalog;
        private SprintState State { get { return store.State; } }
        private int Engine { get { return State.Engine; } }
        private readonly GraphicsCard card;
        private readonly string hardware, screen;
        private readonly ImageSource home,menu;
        private readonly System.Windows.Threading.DispatcherTimer toast=new System.Windows.Threading.DispatcherTimer {Interval=TimeSpan.FromSeconds(4)};
        private readonly WindowChrome chrome;
        private LarpPackage package;
        private PlayerProfile profile;
        private List<Check> checks;
        private readonly List<Entry> entries=new List<Entry>();
        private int page,selected,group;
        private bool busy;
        public Window View { get; private set; }
        private T Find<T>(string name) where T:class { return (T)View.FindName(name); }
        private StackPanel Panel(string name) { return Find<StackPanel>(name); }
        private void Text(string name,string value) { Find<TextBlock>(name).Text=value; }
        private string Scope { get { return Engine+"|"+hardware; } }
        private string EngineLabel { get { return EngineCatalog.Names[Engine]+" · "+EngineCatalog.VersionOf(package); } }
        private IEnumerable<PlayerProfile> Profiles { get {return State.Profiles.Where(p=>p.Engine==Engine&&p.Hardware==hardware);} }

        public Launcher(LarpPackage fork, GraphicsCard detectedCard=null)
        {
            card=detectedCard??GraphicsCard.Detect();
            var bounds=Forms.Screen.PrimaryScreen.Bounds;
            screen=bounds.Width+"x"+bounds.Height;
            hardware=card.Name+(card.MemoryGB>0?" · "+card.MemoryGB+" Go":"")+" · "+screen;
            store=new SprintStore(Path.GetDirectoryName(Path.GetDirectoryName(fork.Root)));
            Localization.Use(State.Language);
            catalog=new EngineCatalog(fork.Root,store);
            using(var stream=Resource("Launcher.xaml")) View=(Window)XamlReader.Load(stream);
            chrome=WindowChrome.GetWindowChrome(View);
            home=Image("Home.png");menu=Image("Menu.png");View.Icon=Image("SixLauncher.ico");
            View.Width=Math.Min(View.Width,SystemParameters.WorkArea.Width);
            View.Height=Math.Min(View.Height,SystemParameters.WorkArea.Height);
            var gpu=Find<Button>("Gpu");
            gpu.Content="▣   "+HardwareDisplay(card.Name)+"    ⌄";gpu.Click+=(s,e)=>Guard(()=>Go(3));
            Find<Button>("WindowMin").Click+=(s,e)=>View.WindowState=WindowState.Minimized;
            Find<Button>("WindowMax").Click+=(s,e)=>ToggleWindow();
            Find<Button>("WindowClose").Click+=(s,e)=>View.Close();
            View.StateChanged+=(s,e)=>UpdateWindowState();
            View.SourceInitialized+=(s,e)=>{
                var source=PresentationSource.FromVisual(View) as HwndSource;
                if(source!=null)source.AddHook(WindowProcedure);
            };
            Find<Button>("Status").Click+=(s,e)=>Guard(()=>Go(5));
            Find<Button>("Secondary").Click+=(s,e)=>Guard(()=>Go(page==0?5:0));
            Find<Button>("Play").Click+=(s,e)=>Guard(Play);
            toast.Tick+=(s,e)=>{toast.Stop();Find<Border>("Toast").Visibility=Visibility.Collapsed;};
            View.PreviewKeyDown+=Keys;
            View.Closing+=(s,e)=>{if(busy)e.Cancel=true;};
            View.Loaded+=(s,e)=>{UpdateChrome();StartPad();};
            View.SizeChanged+=(s,e)=>UpdateChrome();
            View.Closed+=(s,e)=>{pad.Stop();toast.Stop();};
            View.Activated+=(s,e)=>{if(!busy)Guard(()=>{Inspect();if(page==5)Render();else Status();});};
            ApplyLanguage();
            LoadEngine();
            Go(0);
            RecoverSaveJournal();
            UpdateWindowState();
        }

        private void ToggleWindow()
        {
            View.WindowState=View.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
        }
        private void UpdateWindowState()
        {
            bool maximized=View.WindowState==WindowState.Maximized;
            Find<FrameworkElement>("MaxGlyph").Visibility=maximized?Visibility.Collapsed:Visibility.Visible;
            Find<FrameworkElement>("RestoreGlyph").Visibility=maximized?Visibility.Visible:Visibility.Collapsed;
            var button=Find<Button>("WindowMax");
            string label=maximized?Localization.T("window.restore"):Localization.T("window.maximize");
            button.ToolTip=label;
            System.Windows.Automation.AutomationProperties.SetName(button,label);
        }
        private void UpdateChrome()
        {
            if(chrome==null||!View.IsLoaded)return;
            var header=Find<FrameworkElement>("Header");
            if(header.ActualHeight<=0)return;
            try
            {
                double bottom=header.TranslatePoint(new Point(0,header.ActualHeight),View).Y;
                if(bottom>0&&bottom<View.ActualHeight)chrome.CaptionHeight=bottom;
            }
            catch(InvalidOperationException){}
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint { public int X,Y; }
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect { public int Left,Top,Right,Bottom; }
        [StructLayout(LayoutKind.Sequential)]
        private struct MinMaxInfo
        {
            public NativePoint Reserved,MaxSize,MaxPosition,MinTrackSize,MaxTrackSize;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo
        {
            public int Size;
            public NativeRect Monitor,Work;
            public uint Flags;
        }
        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr window,uint flags);
        [DllImport("user32.dll",CharSet=CharSet.Auto)]
        private static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo info);
        private IntPtr WindowProcedure(IntPtr hwnd,int message,IntPtr wParam,IntPtr lParam,ref bool handled)
        {
            if(message!=0x0024)return IntPtr.Zero;
            try
            {
                var info=(MinMaxInfo)Marshal.PtrToStructure(lParam,typeof(MinMaxInfo));
                var monitor=MonitorFromWindow(hwnd,2);
                if(monitor!=IntPtr.Zero)
                {
                    var area=new MonitorInfo{Size=Marshal.SizeOf(typeof(MonitorInfo))};
                    if(GetMonitorInfo(monitor,ref area))
                    {
                        info.MaxPosition.X=area.Work.Left-area.Monitor.Left;
                        info.MaxPosition.Y=area.Work.Top-area.Monitor.Top;
                        info.MaxSize.X=area.Work.Right-area.Work.Left;
                        info.MaxSize.Y=area.Work.Bottom-area.Work.Top;
                        Marshal.StructureToPtr(info,lParam,false);
                    }
                }
            }
            catch(ArgumentException){}
            return IntPtr.Zero;
        }

        private static Stream Resource(string file){return Assembly.GetExecutingAssembly().GetManifestResourceStream(file);}
        private static ImageSource Image(string file)
        {
            using(var stream=Resource(file))
            {
                var image=new System.Windows.Media.Imaging.BitmapImage();
                image.BeginInit();image.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                image.StreamSource=stream;image.EndInit();image.Freeze();return image;
            }
        }
        private void Note(string text)
        {
            Text("Notice",text);Find<Border>("Toast").Visibility=Visibility.Visible;
            toast.Stop();toast.Start();
        }
        private void Guard(Action action)
        {
            if(busy)return;
            try {action();}
            catch(Exception error){MessageBox.Show(View,error.Message,"SixLauncher",MessageBoxButton.OK,MessageBoxImage.Warning);}
        }
        private bool Ask(string text)
        {
            return MessageBox.Show(View,text,"SixLauncher",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
        }

        private void Status()
        {
            bool ok=checks.All(c=>c.Ok);
            Text("Signal",ok?"✓":"!");
            Text("StatusTitle",ok?Localization.T("status.ready"):Localization.T("status.issues"));
            Text("StatusLine",Localization.Format("status.summary",EngineLabel,profile.Name,checks.Count(c=>c.Ok),checks.Count));
            Text("PlayText",(ok?Localization.T("action.play"):Localization.T("action.diagnostic")).ToUpperInvariant());
            Find<Button>("Secondary").Content=(page==0?Localization.T("action.verify"):Localization.T("action.home")).ToUpperInvariant();
        }

        private void Go(int index)
        {
            page=(index+PageCount)%PageCount;settingSearch="";selected=page==4?Engine:0;group=0;
            Inspect();Render();
        }

        private void ApplyLanguage()
        {
            View.Title=Localization.T("app.title","SixLauncher");
            View.FlowDirection=Localization.IsRightToLeft?System.Windows.FlowDirection.RightToLeft:System.Windows.FlowDirection.LeftToRight;
            View.Resources["DisplayFont"]=Localization.UsesComplexScript?new FontFamily("Segoe UI"):new FontFamily("Impact");
            var gpu=Find<Button>("Gpu");
            gpu.Content="▣   "+HardwareDisplay(card.Name)+"    ⌄";
            string min=Localization.T("window.minimize"), close=Localization.T("window.close");
            var minButton=Find<Button>("WindowMin");
            minButton.ToolTip=min;System.Windows.Automation.AutomationProperties.SetName(minButton,min);
            var closeButton=Find<Button>("WindowClose");
            closeButton.ToolTip=close;System.Windows.Automation.AutomationProperties.SetName(closeButton,close);
            UpdateWindowState();
            ApplyDirectionLayout();
        }

        private void ApplyDirectionLayout()
        {
            bool rtl=Localization.IsRightToLeft;
            System.Windows.FlowDirection direction=rtl?System.Windows.FlowDirection.RightToLeft:System.Windows.FlowDirection.LeftToRight;
            var body=Find<Grid>("BodyGrid");
            var main=Find<Grid>("MainPanel");
            var help=Find<StackPanel>("Help");
            body.FlowDirection=main.FlowDirection=help.FlowDirection=direction;
            if(rtl){
                body.ColumnDefinitions[0].Width=new GridLength(1,GridUnitType.Star);
                body.ColumnDefinitions[1].Width=new GridLength(90);
                body.ColumnDefinitions[2].Width=new GridLength(735);
                Grid.SetColumn(main,2);Grid.SetColumn(help,0);
            }else{
                body.ColumnDefinitions[0].Width=new GridLength(735);
                body.ColumnDefinitions[1].Width=new GridLength(90);
                body.ColumnDefinitions[2].Width=new GridLength(1,GridUnitType.Star);
                Grid.SetColumn(main,0);Grid.SetColumn(help,2);
            }
            var brand=Find<StackPanel>("BrandPanel");
            var tools=Find<StackPanel>("HeaderTools");
            brand.FlowDirection=tools.FlowDirection=direction;
            brand.HorizontalAlignment=rtl?HorizontalAlignment.Right:HorizontalAlignment.Left;
            tools.HorizontalAlignment=rtl?HorizontalAlignment.Left:HorizontalAlignment.Right;
            var navigation=Find<StackPanel>("Navigation");
            var tabs=Find<StackPanel>("Tabs");
            var actions=Find<WrapPanel>("Actions");
            navigation.FlowDirection=tabs.FlowDirection=actions.FlowDirection=direction;
            navigation.HorizontalAlignment=rtl?HorizontalAlignment.Right:HorizontalAlignment.Left;
            tabs.HorizontalAlignment=rtl?HorizontalAlignment.Right:HorizontalAlignment.Left;
            actions.HorizontalAlignment=rtl?HorizontalAlignment.Right:HorizontalAlignment.Left;
            var heading=Find<DockPanel>("Heading");
            heading.FlowDirection=direction;
            var title=Find<TextBlock>("Title");
            var context=Find<TextBlock>("Context");
            title.TextAlignment=rtl?TextAlignment.Right:TextAlignment.Left;
            context.TextAlignment=rtl?TextAlignment.Left:TextAlignment.Right;
            context.Margin=rtl?new Thickness(0,0,16,0):new Thickness(16,0,0,0);
            var helpTitle=Find<TextBlock>("HelpTitle");
            var helpText=Find<TextBlock>("HelpText");
            helpTitle.TextAlignment=helpText.TextAlignment=rtl?TextAlignment.Right:TextAlignment.Left;
            var footer=Find<DockPanel>("Footer");
            footer.FlowDirection=direction;
            var play=Find<Button>("Play");
            var secondary=Find<Button>("Secondary");
            var status=Find<Button>("Status");
            DockPanel.SetDock(play,rtl?Dock.Left:Dock.Right);
            DockPanel.SetDock(secondary,rtl?Dock.Left:Dock.Right);
            status.HorizontalAlignment=rtl?HorizontalAlignment.Right:HorizontalAlignment.Left;
            play.FlowDirection=secondary.FlowDirection=status.FlowDirection=direction;
            play.Margin=rtl?new Thickness(6,0,28,0):new Thickness(28,0,6,0);
        }
        private static readonly Brush Dark=new SolidColorBrush(Color.FromRgb(40,23,46));
        private static readonly Brush Line=new SolidColorBrush(Color.FromArgb(75,255,255,255));
        private static readonly Brush Tint=new SolidColorBrush(Color.FromArgb(26,255,255,255));
        private static TextBlock Label(string text,double size)
        {
            return new TextBlock{Text=text,FontSize=size,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
        }
        private Button ButtonFor(string title,Action action)
        {
            var b=new Button{Content=title.ToUpperInvariant(),Margin=new Thickness(0,0,14,0)};
            b.Click+=(s,e)=>Guard(action);return b;
        }
        private void Tool(string label,Action run)
        {
            var button=ButtonFor(label,run);button.FontSize=19;
            Find<WrapPanel>("Actions").Children.Add(button);
        }
        private void Tab(string title,bool active,Action action,bool nav)
        {
            var b=ButtonFor(title,action);
            b.Margin=new Thickness(4,0,4,0);
            b.Height=nav?43:36;b.Padding=new Thickness(nav?18:13,0,nav?18:13,0);
            b.FontSize=nav?22:19;
            b.RenderTransform=new SkewTransform(-8,0,0,20);
            b.Background=active?Brushes.White:Tint;b.BorderBrush=Line;
            b.Foreground=active?Dark:Brushes.White;
            Panel(nav?"Navigation":"Tabs").Children.Add(b);
        }
        private Button Shortcut(string key,int direction)
        {
            var button=ButtonFor(key,()=>Go(page+direction));
            button.FontFamily=new FontFamily("Segoe UI");
            button.FontWeight=FontWeights.Bold;
            button.FontSize=16;
            button.Background=Brushes.White;
            button.Foreground=Dark;
            button.Padding=new Thickness(6,0,6,0);
            button.Height=25;
            button.Margin=new Thickness(direction>0?12:0,0,direction<0?12:0,0);
            return button;
        }
        private void Render()
        {
            bool front=page==0;
            Find<Image>("Art").Source=front?home:menu;
            foreach(string part in new[]{"Rows","Tabs","Navigation"})Panel(part).Children.Clear();
            Find<WrapPanel>("Actions").Children.Clear();entries.Clear();
            var nav=Panel("Navigation");
            nav.Children.Add(Shortcut("Q",-1));
            for(int i=0;i<PageCount;i++){int j=i;Tab(PageName(i),i==page,()=>Go(j),true);}
            nav.Children.Add(Shortcut("E",1));
            var title=Find<TextBlock>("Title");
            title.Text=PageName(page).ToUpperInvariant();
            title.FontSize=front?74:30;title.RenderTransform=new SkewTransform(front?-9:0,0,0,44);
            title.Margin=new Thickness(front?7:0,0,0,0);
            Find<DockPanel>("Heading").Margin=front?new Thickness(0,17,0,27):new Thickness(0,0,0,15);
            Text("Context",front?"":EngineLabel+"    /    "+profile.Name);
            Find<StackPanel>("Help").Visibility=front?Visibility.Hidden:Visibility.Visible;
            BuildPage();
            var scroll=Find<ScrollViewer>("Scroll");
            scroll.MaxHeight=(page==2||page==7)?316:front?288:383;
            Panel("Tabs").Margin=new Thickness(0,0,0,page==2?14:0);
            for(int i=0;i<entries.Count;i++) DrawRow(i);
            Highlight(Math.Min(selected,entries.Count-1));
            Status();
        }
    }
}

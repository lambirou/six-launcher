using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace SixLauncher
{
    internal sealed partial class Launcher
    {
        private sealed class Entry
        {
            public string Label,Value,Help;
            public Action<int> Step;
            public Action Activate;
            public Button Face;
            public int Index,Count;
        }
        private void Row(string name,string value,string help,Action activate=null)
        {
            entries.Add(new Entry{Label=name,Value=value,Help=help,Activate=activate});
        }
        private void Cycle(string label,string value,string help,int index,int count,Action<int> step)
        {
            entries.Add(new Entry{Label=label,Value=value,Help=help,Index=index,Count=count,Step=step});
        }

        private void DrawRow(int index)
        {
            Entry r=entries[index];
            bool rtl=Localization.IsRightToLeft;
            var face=r.Face=new Button{Height=page==0?66:62,FontFamily=new FontFamily("Segoe UI"),FontSize=22,
                HorizontalContentAlignment=HorizontalAlignment.Stretch,BorderThickness=new Thickness(0,0,0,1),BorderBrush=Line,
                Padding=new Thickness(16,0,12,0)};
            var box=new DockPanel{FlowDirection=rtl?System.Windows.FlowDirection.RightToLeft:System.Windows.FlowDirection.LeftToRight};
            var tail=new StackPanel{Orientation=Orientation.Horizontal,FlowDirection=System.Windows.FlowDirection.LeftToRight};
            DockPanel.SetDock(tail,rtl?Dock.Left:Dock.Right);
            var value=Label(r.Value,21);
            value.FontWeight=FontWeights.SemiBold;value.MaxWidth=345;
            value.TextAlignment=rtl?TextAlignment.Right:TextAlignment.Left;
            tail.Children.Add(value);
            if(r.Step!=null)
            {
                var count=Label((r.Index<0?"–":(r.Index+1).ToString())+"   /   "+r.Count,17);
                count.Margin=new Thickness(16,0,8,0);count.Opacity=.8;
                tail.Children.Add(count);
                foreach(int direction in new[]{-1,1})
                {
                    var arrow=Label(direction<0?(rtl?"›":"‹"):(rtl?"‹":"›"),32);
                    arrow.TextAlignment=TextAlignment.Center;
                    arrow.Width=36;arrow.Height=52;arrow.Background=Brushes.Transparent;
                    arrow.PreviewMouseLeftButtonDown+=(s,e)=>{e.Handled=true;Guard(()=>Adjust(index,direction));};
                    tail.Children.Add(arrow);
                }
            }
            else if(r.Activate!=null) tail.Children.Add(Label(rtl?"   ‹":"   ›",28));
            if(rtl)
            {
                var items=new List<UIElement>();
                foreach(UIElement item in tail.Children)items.Add(item);
                tail.Children.Clear();
                for(int i=items.Count-1;i>=0;i--)tail.Children.Add(items[i]);
            }
            box.Children.Add(tail);
            var text=Label(r.Label,22);text.Margin=new Thickness(0,0,12,0);text.TextAlignment=rtl?TextAlignment.Right:TextAlignment.Left;box.Children.Add(text);
            face.Content=box;
            System.Windows.Automation.AutomationProperties.SetName(face,r.Label+" "+r.Value);
            face.GotKeyboardFocus+=(s,e)=>Highlight(index);
            face.Click+=(s,e)=>Guard(()=>{Highlight(index);if(page==4)return;if(r.Activate!=null)r.Activate();else if(r.Step!=null)Adjust(index,1);});
            Panel("Rows").Children.Add(face);
        }
        private void Highlight(int index)
        {
            if(index<0||index>=entries.Count)return;
            selected=index;
            for(int i=0;i<entries.Count;i++)
            {
                var button=entries[i].Face;
                button.Background=i==index?(Brush)View.Resources["Selection"]:Brushes.Transparent;
                button.Foreground=i==index?Dark:Brushes.White;
            }
            Text("HelpTitle",entries[index].Label.ToUpperInvariant());
            Text("HelpText",entries[index].Help);
            if(View.IsLoaded)
            {
                Find<ScrollViewer>("Scroll").UpdateLayout();
                entries[index].Face.BringIntoView();
            }
        }
        private void Adjust(int i,int direction)
        {
            if(i<0||i>=entries.Count||entries[i].Step==null)return;
            selected=i;entries[i].Step(direction);Inspect();Render();
        }
        private void ChangeGroup(int i)
        {
            group=i;selected=0;Render();
        }
        private void Keys(object sender,KeyEventArgs e)
        {
            if(busy)return;
            if(e.Key==Key.S&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;Guard(Apply);return;}
            if(Keyboard.Modifiers!=ModifierKeys.None)return;
            if(e.Key==Key.Enter && Keyboard.FocusedElement is Button && !entries.Any(r=>r.Face==Keyboard.FocusedElement))return;
            e.Handled=Input(e.Key);
        }
        private bool Input(Key key)
        {
            switch(key)
            {
                case Key.Q: Guard(()=>Go(page-1));break;
                case Key.E: Guard(()=>Go(page+1));break;
                case Key.Escape: Guard(()=>Go(0));break;
                case Key.Up:case Key.Down:
                    if(entries.Count>0){int i=(selected+entries.Count+(key==Key.Up?-1:1))%entries.Count;Highlight(i);entries[i].Face.Focus();}
                    break;
                case Key.Left:case Key.Right: Guard(()=>Adjust(selected,key==Key.Left?-1:1));break;
                case Key.Enter:
                    if(page==4){Guard(()=>{Choose(selected);Go(0);});break;}
                    if(entries.Count>0) Guard(()=>{var row=entries[selected];if(row.Activate!=null)row.Activate();else Adjust(selected,1);});break;
                default:return false;
            }
            return true;
        }
        [DllImport("xinput1_4.dll",EntryPoint="XInputGetState")]
        private static extern uint Controller(uint index,out PadState state);
        [StructLayout(LayoutKind.Sequential)]
        private struct PadState
        {
            public uint Packet;
            public ushort Buttons;
            public byte LT,RT;
            public short LX,LY,RX,RY;
        }
        private readonly DispatcherTimer pad=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(60)};
        private ushort previous;
        private void StartPad()
        {
            pad.Tick+=(s,e)=>{
                if(!View.IsActive||busy||!View.IsEnabled)return;
                PadState info;
                try {if(Controller(0,out info)!=0){previous=0;return;}}
                catch(DllNotFoundException){pad.Stop();return;}
                catch(EntryPointNotFoundException){pad.Stop();return;}
                int pressed=info.Buttons&~previous;previous=info.Buttons;
                switch(pressed)
                {
                    case 1:Input(Key.Up);break;case 2:Input(Key.Down);break;
                    case 4:Input(Key.Left);break;case 8:Input(Key.Right);break;
                    case 256:Input(Key.Q);break;case 512:Input(Key.E);break;
                    case 4096:Input(Key.Enter);break;case 8192:Input(Key.Escape);break;
                    case 16384:if(page==2)Guard(()=>ChangeGroup((group+1)%Panel("Tabs").Children.Count));break;
                    case 32768:Guard(Play);break;
                }
            };
            pad.Start();
        }
    }
}

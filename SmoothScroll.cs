using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LumaLauncher;
// Opt-in page and popup scroll viewers use pixel offsets, keeping headings and
// differently sized rows from snapping to item boundaries.
public static class SmoothScroll
{
 public static bool AnimationsEnabled {get;set;}=true;
 public static readonly DependencyProperty EnabledProperty=DependencyProperty.RegisterAttached("Enabled",typeof(bool),typeof(SmoothScroll),new PropertyMetadata(false,Changed));
 static readonly DependencyProperty StateProperty=DependencyProperty.RegisterAttached("State",typeof(Motion),typeof(SmoothScroll));
 public static bool GetEnabled(DependencyObject element)=>(bool)element.GetValue(EnabledProperty);
 public static void SetEnabled(DependencyObject element,bool value)=>element.SetValue(EnabledProperty,value);
 static void Changed(DependencyObject element,DependencyPropertyChangedEventArgs args)
 {
  if(element is not ScrollViewer viewer)return;
  if(viewer.GetValue(StateProperty) is Motion previous){previous.Detach();viewer.ClearValue(StateProperty);}
  if(args.NewValue is true){var motion=new Motion(viewer);viewer.SetValue(StateProperty,motion);motion.Attach();}
 }
 sealed class Motion(ScrollViewer viewer)
 {
  bool running;double target;long timestamp;ComboBox? owner;
  public void Attach(){viewer.PreviewMouseWheel+=Wheel;viewer.PreviewMouseDown+=MouseDown;viewer.PreviewKeyDown+=KeyDown;viewer.Loaded+=Loaded;viewer.Unloaded+=Unloaded;viewer.IsVisibleChanged+=VisibilityChanged;if(viewer.IsLoaded)ConnectOwner();}
  public void Detach(){Stop();DisconnectOwner();viewer.PreviewMouseWheel-=Wheel;viewer.PreviewMouseDown-=MouseDown;viewer.PreviewKeyDown-=KeyDown;viewer.Loaded-=Loaded;viewer.Unloaded-=Unloaded;viewer.IsVisibleChanged-=VisibilityChanged;}
  void ConnectOwner(){if(owner!=null||viewer.TemplatedParent is not ComboBox combo)return;owner=combo;owner.PreviewKeyDown+=KeyDown;owner.DropDownClosed+=Closed;}
  void DisconnectOwner(){if(owner==null)return;owner.PreviewKeyDown-=KeyDown;owner.DropDownClosed-=Closed;owner=null;}
  void Loaded(object sender,RoutedEventArgs e)=>ConnectOwner();
  void Closed(object? sender,EventArgs e)=>Stop();
  void Stop(){if(!running)return;running=false;CompositionTarget.Rendering-=Frame;}
  void Unloaded(object sender,RoutedEventArgs e){Stop();DisconnectOwner();}
  void VisibilityChanged(object sender,DependencyPropertyChangedEventArgs e){if(!viewer.IsVisible)Stop();}
  void MouseDown(object sender,MouseButtonEventArgs e)=>Stop();
  void KeyDown(object sender,KeyEventArgs e)=>Stop();
  void Wheel(object sender,MouseWheelEventArgs e)
  {
   // Handle even at an edge, so an open popup cannot scroll the page beneath it.
   for(var child=e.OriginalSource as DependencyObject;child!=null&&child!=viewer;child=child is Visual||child is System.Windows.Media.Media3D.Visual3D?VisualTreeHelper.GetParent(child):LogicalTreeHelper.GetParent(child))
    if(child is ScrollViewer nested&&nested!=viewer&&nested.ScrollableHeight>0)return;
   if(e.Delta==0)return;e.Handled=true;
   int lines=SystemParameters.WheelScrollLines;if(lines==0){Stop();return;}
   double step=lines<0?Math.Max(24,viewer.ViewportHeight*.85):lines*18.0;
   if(!running)target=viewer.VerticalOffset;target=Math.Clamp(target-e.Delta/120.0*step,0,viewer.ScrollableHeight);
   if(!AnimationsEnabled||!SystemParameters.ClientAreaAnimation){Stop();viewer.ScrollToVerticalOffset(target);return;}
   if(Math.Abs(target-viewer.VerticalOffset)<.15){Stop();return;}
   if(!running){running=true;timestamp=Stopwatch.GetTimestamp();CompositionTarget.Rendering+=Frame;}
  }
  void Frame(object? sender,EventArgs e)
  {
   if(!viewer.IsVisible||!viewer.IsLoaded){Stop();return;}
   target=Math.Clamp(target,0,viewer.ScrollableHeight);var now=Stopwatch.GetTimestamp();double elapsed=Math.Min(.05,(now-timestamp)/(double)Stopwatch.Frequency);timestamp=now;
   double distance=target-viewer.VerticalOffset;
   if(!AnimationsEnabled||Math.Abs(distance)<.2){viewer.ScrollToVerticalOffset(target);Stop();return;}
   // Time-based easing feels the same on 60 Hz and higher refresh rate displays.
   viewer.ScrollToVerticalOffset(viewer.VerticalOffset+distance*(1-Math.Exp(-elapsed/.045)));
  }
 }
}

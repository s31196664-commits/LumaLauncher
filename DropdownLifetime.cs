using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LumaLauncher;

// Popup has its own HWND and does not follow a scrolled or moved owner. Dismiss
// the dropdown when its anchor changes; leave its own list scrolling untouched.
public static class DropdownLifetime
{
 public static readonly DependencyProperty EnabledProperty=DependencyProperty.RegisterAttached("Enabled",typeof(bool),typeof(DropdownLifetime),new PropertyMetadata(false,Changed));
 static readonly DependencyProperty StateProperty=DependencyProperty.RegisterAttached("State",typeof(Lifetime),typeof(DropdownLifetime));
 public static bool GetEnabled(DependencyObject element)=>(bool)element.GetValue(EnabledProperty);
 public static void SetEnabled(DependencyObject element,bool value)=>element.SetValue(EnabledProperty,value);
 static void Changed(DependencyObject element,DependencyPropertyChangedEventArgs args)
 {
  if(element is not FrameworkElement root)return;
  if(root.GetValue(StateProperty) is Lifetime previous){previous.Detach();root.ClearValue(StateProperty);}
  if(args.NewValue is true){var lifetime=new Lifetime(root);root.SetValue(StateProperty,lifetime);lifetime.Attach();}
 }
 sealed class Lifetime(FrameworkElement root)
 {
  ComboBox? owner;Window? window;readonly List<ScrollViewer> ancestors=[];
  public void Attach(){root.Loaded+=Loaded;root.Unloaded+=Unloaded;root.IsVisibleChanged+=VisibilityChanged;if(root.IsLoaded)Connect();}
  public void Detach(){Close();Disconnect();root.Loaded-=Loaded;root.Unloaded-=Unloaded;root.IsVisibleChanged-=VisibilityChanged;}
  void Loaded(object sender,RoutedEventArgs e)=>Connect();
  void Connect()
  {
   if(owner!=null||root.TemplatedParent is not ComboBox combo)return;
   owner=combo;owner.DropDownOpened+=Opened;owner.DropDownClosed+=Closed;
   if(owner.IsDropDownOpen)Observe();
  }
  void Disconnect(){StopObserving();if(owner==null)return;owner.DropDownOpened-=Opened;owner.DropDownClosed-=Closed;owner=null;}
  void Unloaded(object sender,RoutedEventArgs e){Close();Disconnect();}
  void VisibilityChanged(object sender,DependencyPropertyChangedEventArgs e){if(!root.IsVisible)Close();}
  void Opened(object? sender,EventArgs e)=>Observe();
  void Closed(object? sender,EventArgs e)=>StopObserving();
  void Observe()
  {
   StopObserving();if(owner==null)return;
   for(DependencyObject? current=VisualTreeHelper.GetParent(owner);current!=null;current=VisualTreeHelper.GetParent(current))
    if(current is ScrollViewer viewer){ancestors.Add(viewer);viewer.ScrollChanged+=AncestorScrolled;}
   window=Window.GetWindow(owner);if(window==null)return;
   window.LocationChanged+=WindowChanged;window.SizeChanged+=WindowResized;window.StateChanged+=WindowChanged;window.Deactivated+=WindowChanged;
  }
  void StopObserving()
  {
   foreach(var viewer in ancestors)viewer.ScrollChanged-=AncestorScrolled;ancestors.Clear();
   if(window==null)return;
   window.LocationChanged-=WindowChanged;window.SizeChanged-=WindowResized;window.StateChanged-=WindowChanged;window.Deactivated-=WindowChanged;window=null;
  }
  void AncestorScrolled(object sender,ScrollChangedEventArgs e)
  {
   // ScrollChanged bubbles. Only the subscribed ancestor's own offset matters,
   // never a nested viewer or the dropdown list's ScrollViewer.
   if(ReferenceEquals(sender,e.OriginalSource)&&(e.VerticalChange!=0||e.HorizontalChange!=0))Close();
  }
  void WindowChanged(object? sender,EventArgs e)=>Close();
  void WindowResized(object sender,SizeChangedEventArgs e)=>Close();
  void Close(){if(owner?.IsDropDownOpen==true)owner.SetCurrentValue(ComboBox.IsDropDownOpenProperty,false);}
 }
}

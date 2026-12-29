using System;
using System.Windows;
using System.Windows.Controls;
namespace EzeeUI.Wpf
{
    public partial class PageBar : UserControl
    {
        public PageBar() { InitializeComponent(); }
        public event EventHandler<PageRequestedEventArgs> PageRequested;
        public static readonly DependencyProperty PageIndexProperty = DependencyProperty.Register(nameof(PageIndex), typeof(int), typeof(PageBar), new PropertyMetadata(0, Changed), v => (int)v >= 0);
        public static readonly DependencyProperty PageSizeProperty = DependencyProperty.Register(nameof(PageSize), typeof(int), typeof(PageBar), new PropertyMetadata(25, Changed), v => (int)v >= 1 && (int)v <= 250);
        public static readonly DependencyProperty TotalCountProperty = DependencyProperty.Register(nameof(TotalCount), typeof(int), typeof(PageBar), new PropertyMetadata(0, Changed), v => (int)v >= 0);
        public static readonly DependencyProperty BusyProperty = DependencyProperty.Register(nameof(Busy), typeof(bool), typeof(PageBar), new PropertyMetadata(false, Changed));
        private static readonly DependencyPropertyKey CanPreviousPropertyKey = DependencyProperty.RegisterReadOnly(nameof(CanPrevious), typeof(bool), typeof(PageBar), new PropertyMetadata(false));
        private static readonly DependencyPropertyKey CanNextPropertyKey = DependencyProperty.RegisterReadOnly(nameof(CanNext), typeof(bool), typeof(PageBar), new PropertyMetadata(false));
        private static readonly DependencyPropertyKey StatusTextPropertyKey = DependencyProperty.RegisterReadOnly(nameof(StatusText), typeof(string), typeof(PageBar), new PropertyMetadata("0 records"));
        public static readonly DependencyProperty CanPreviousProperty = CanPreviousPropertyKey.DependencyProperty;
        public static readonly DependencyProperty CanNextProperty = CanNextPropertyKey.DependencyProperty;
        public static readonly DependencyProperty StatusTextProperty = StatusTextPropertyKey.DependencyProperty;
        public int PageIndex { get => (int)GetValue(PageIndexProperty); set => SetValue(PageIndexProperty,value); }
        public int PageSize { get => (int)GetValue(PageSizeProperty); set => SetValue(PageSizeProperty,value); }
        public int TotalCount { get => (int)GetValue(TotalCountProperty); set => SetValue(TotalCountProperty,value); }
        public bool Busy { get => (bool)GetValue(BusyProperty); set => SetValue(BusyProperty,value); }
        public bool CanPrevious => (bool)GetValue(CanPreviousProperty);
        public bool CanNext => (bool)GetValue(CanNextProperty);
        public string StatusText => (string)GetValue(StatusTextProperty);
        private static void Changed(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var p=(PageBar)d;
            var pageCount=p.TotalCount == 0 ? 0 : ((long)p.TotalCount + p.PageSize - 1)/p.PageSize;
            p.SetValue(CanPreviousPropertyKey, !p.Busy && p.PageIndex > 0);
            p.SetValue(CanNextPropertyKey, !p.Busy && (long)p.PageIndex+1<pageCount);
            p.SetValue(StatusTextPropertyKey, p.Busy ? "Loading…" : p.TotalCount==0 ? "0 records" : $"Page {(long)p.PageIndex+1} of {pageCount} • {p.TotalCount:N0} records");
        }
        private void PreviousClick(object sender,RoutedEventArgs e){ if(CanPrevious)PageRequested?.Invoke(this,new PageRequestedEventArgs(PageIndex-1)); }
        private void NextClick(object sender,RoutedEventArgs e){ if(CanNext)PageRequested?.Invoke(this,new PageRequestedEventArgs(PageIndex+1)); }
    }
    public sealed class PageRequestedEventArgs : EventArgs
    {
        public PageRequestedEventArgs(int pageIndex){PageIndex=pageIndex;}
        public int PageIndex {get;}
    }
}

using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using QRCodeMaker.Core;

namespace QRCodeMaker.Windows;

/// <summary>A text box with its name above it and a gray example inside.</summary>
public sealed class Field : Control
{
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(nameof(Label), typeof(string), typeof(Field), new PropertyMetadata(""));
    public static readonly DependencyProperty HintProperty = DependencyProperty.Register(nameof(Hint), typeof(string), typeof(Field), new PropertyMetadata(""));
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(Field),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, FollowDirection, null, false, UpdateSourceTrigger.PropertyChanged));
    public static readonly DependencyProperty HasLinesProperty = DependencyProperty.Register(nameof(HasLines), typeof(bool), typeof(Field), new PropertyMetadata(false));
    private static readonly DependencyPropertyKey WritingDirectionKey = DependencyProperty.RegisterReadOnly(nameof(WritingDirection), typeof(FlowDirection), typeof(Field), new PropertyMetadata(FlowDirection.LeftToRight));
    public static readonly DependencyProperty WritingDirectionProperty = WritingDirectionKey.DependencyProperty;

    static Field() => FlowDirectionProperty.OverrideMetadata(typeof(Field), new FrameworkPropertyMetadata(FollowDirection));

    public string Label { get => (string)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public string Hint { get => (string)GetValue(HintProperty); set => SetValue(HintProperty, value); }
    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }

    /// <summary>True when the box takes several lines and fills the height it gets.</summary>
    public bool HasLines { get => (bool)GetValue(HasLinesProperty); set => SetValue(HasLinesProperty, value); }

    /// <summary>Goes by what is typed, so that a link is never turned around in Arabic. An empty box goes with the window.</summary>
    public FlowDirection WritingDirection => (FlowDirection)GetValue(WritingDirectionProperty);

    private static void FollowDirection(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var field = (Field)sender;
        var direction = field.Text is not { Length: > 0 } text ? field.FlowDirection
            : Texts.RunsRightToLeft(text) == true ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        field.SetValue(WritingDirectionKey, direction);
    }
}

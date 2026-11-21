using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Ganttly.App.Dialogs;

/// <summary>A button in a <see cref="DialogWindow"/>: its label, what it returns, and whether Enter presses it.</summary>
public sealed record DialogChoice(string Label, string Value, bool IsDefault = false);

/// <summary>
/// A small modal window: a title, some content and a row of buttons on the
/// right. Escape closes it with no result.
/// </summary>
public class DialogWindow : Window
{
    private readonly StackPanel _buttons = new() { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };

    public DialogWindow(string title, Control body)
    {
        Title = title;
        SizeToContent = SizeToContent.WidthAndHeight;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        MinWidth = 340;
        Background = Brushes.White;
        Content = new StackPanel
        {
            Margin = new Thickness(24, 20, 24, 20),
            Spacing = 16,
            MaxWidth = 520,
            Children =
            {
                new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeight.SemiBold },
                body,
                _buttons,
            },
        };
    }

    /// <summary>Adds a button; <paramref name="onClick"/> runs when it's pressed.</summary>
    public Button AddButton(string label, Action onClick, bool isDefault = false)
    {
        var b = new Button { Content = label, IsDefault = isDefault, MinWidth = 80, HorizontalContentAlignment = HorizontalAlignment.Center };
        if (isDefault) b.Classes.Add("accent");
        b.Click += (_, _) => onClick();
        _buttons.Children.Add(b);
        return b;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    /// <summary>Shows a message with buttons; returns the chosen button's value, or null if closed.</summary>
    public static Task<string?> Choose(Window owner, string title, string message, params DialogChoice[] choices)
    {
        var dialog = new DialogWindow(title, new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap });
        foreach (var c in choices) dialog.AddButton(c.Label, () => dialog.Close(c.Value), c.IsDefault);
        return dialog.ShowDialog<string?>(owner);
    }

    /// <summary>An error with an OK button.</summary>
    public static Task Error(Window owner, string title, string message) =>
        Choose(owner, title, message, new DialogChoice("OK", "ok", IsDefault: true));
}

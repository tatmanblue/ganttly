using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace Ganttly.App.Grid;

/// <summary>
/// A borderless text box that commits on Enter or when focus leaves. If
/// <see cref="Commit"/> is rejected, the cell flashes red and goes back to its value.
/// Escape puts the value back without committing.
/// </summary>
public sealed class EditCell : TextBox
{
    private string currentValue = "";
    private IDisposable? flash;

    public EditCell()
    {
        Classes.Add("cell");
    }

    protected override Type StyleKeyOverride => typeof(TextBox);

    /// <summary>Applies the typed text; returns false to reject it.</summary>
    public required Func<string, bool> OnCommit { get; init; }

    /// <summary>Called when the cell gets focus (the grid selects its row).</summary>
    public Action? OnFocus { get; init; }

    /// <summary>Typing accepts digits only.</summary>
    public bool DigitsOnly { get; init; }

    /// <summary>The value shown. While the cell is being edited the text being typed is kept.</summary>
    public string Value
    {
        get => currentValue;
        set
        {
            currentValue = value;
            if (!IsFocused) Text = value;
        }
    }

    /// <summary>Applies what was typed, if it differs from the value. Also used before a save, so an edit in progress isn't lost.</summary>
    public void Commit()
    {
        var text = Text ?? "";
        if (text == currentValue) return;
        if (OnCommit(text))
        {
            // The controller has updated Value by now; show it in its usual form.
            Text = currentValue;
            return;
        }
        Text = currentValue;
        Classes.Add("bad");
        flash?.Dispose();
        flash = DispatcherTimer.RunOnce(() => Classes.Remove("bad"), TimeSpan.FromMilliseconds(900));
    }

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        OnFocus?.Invoke();
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        Commit();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyModifiers == KeyModifiers.None && e.Key is Key.Enter or Key.Return)
        {
            Commit();
            e.Handled = true;
            return;
        }
        if (e.KeyModifiers == KeyModifiers.None && e.Key == Key.Escape)
        {
            Text = currentValue;
            e.Handled = true;
            return;
        }
        base.OnKeyDown(e);
    }

    protected override void OnTextInput(TextInputEventArgs e)
    {
        if (DigitsOnly && e.Text is { } t && !t.All(char.IsAsciiDigit))
        {
            e.Handled = true;
            return;
        }
        base.OnTextInput(e);
    }
}

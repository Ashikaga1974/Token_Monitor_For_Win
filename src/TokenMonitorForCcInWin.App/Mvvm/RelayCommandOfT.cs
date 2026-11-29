using System.Windows.Input;

namespace TokenMonitorForCcInWin.App.Mvvm;

/// <summary>
/// A synchronous ICommand with a typed command parameter.
/// </summary>
public sealed class RelayCommand<T> : ICommand
{
    private readonly Action<T?> _execute;
    private readonly Predicate<T?>? _canExecute;

    /// <summary>
    /// Creates the command with a parameterized action.
    /// </summary>
    public RelayCommand(Action<T?> execute, Predicate<T?>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    /// <inheritdoc />
    public event EventHandler? CanExecuteChanged;

    /// <inheritdoc />
    public bool CanExecute(object? parameter) => _canExecute?.Invoke((T?)parameter) ?? true;

    /// <inheritdoc />
    public void Execute(object? parameter) => _execute((T?)parameter);

    /// <summary>
    /// Tells the binding system that the can-execute state has changed.
    /// </summary>
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

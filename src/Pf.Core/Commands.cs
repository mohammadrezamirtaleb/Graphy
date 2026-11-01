using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Pf.Core;

public interface ICommand
{
    string Description { get; }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Justification = "Do/Undo is the canonical Command pattern naming per PLAN.md §5.5.")]
    void Do();

    void Undo();
    bool TryMerge(ICommand nextCommand);
    string ToScript();
}

public class CommandExecutedEventArgs(ICommand command, bool isUndo) : EventArgs
{
    public ICommand Command { get; } = command ?? throw new ArgumentNullException(nameof(command));
    public bool IsUndo { get; } = isUndo;
    public DateTime Timestamp { get; } = DateTime.UtcNow;
}

public class CommandManager
{
    private readonly Stack<ICommand> _undoStack = new();
    private readonly Stack<ICommand> _redoStack = new();
    private MacroCommand? _activeMacro;

    public event EventHandler<CommandExecutedEventArgs>? CommandExecuted;

    public bool CanUndo => _undoStack.Count > 0;
    public bool CanRedo => _redoStack.Count > 0;

    public ICommand? LastCommand => _undoStack.Count > 0 ? _undoStack.Peek() : null;

    public IReadOnlyCollection<ICommand> UndoHistory => _undoStack.ToArray();
    public IReadOnlyCollection<ICommand> RedoHistory => _redoStack.ToArray();

    public void BeginMacro(string description)
    {
        _activeMacro = new MacroCommand(description);
    }

    public void EndMacro()
    {
        if (_activeMacro != null && _activeMacro.Count > 0)
        {
            var macro = _activeMacro;
            _activeMacro = null;
            Execute(macro);
        }
        else
        {
            _activeMacro = null;
        }
    }

    public void Execute(ICommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (_activeMacro != null)
        {
            command.Do();
            _activeMacro.Add(command);
            return;
        }

        command.Do();

        if (_undoStack.Count > 0 && _undoStack.Peek().TryMerge(command))
        {
            // Merged into previous command (e.g. typing rapid characters into same cell)
        }
        else
        {
            _undoStack.Push(command);
        }

        _redoStack.Clear();
        CommandExecuted?.Invoke(this, new CommandExecutedEventArgs(command, isUndo: false));
    }

    public void Undo()
    {
        if (_undoStack.Count == 0) return;

        var cmd = _undoStack.Pop();
        cmd.Undo();
        _redoStack.Push(cmd);
        CommandExecuted?.Invoke(this, new CommandExecutedEventArgs(cmd, isUndo: true));
    }

    public void Redo()
    {
        if (_redoStack.Count == 0) return;

        var cmd = _redoStack.Pop();
        cmd.Do();
        _undoStack.Push(cmd);
        CommandExecuted?.Invoke(this, new CommandExecutedEventArgs(cmd, isUndo: false));
    }

    public void Clear()
    {
        _undoStack.Clear();
        _redoStack.Clear();
    }
}

public class MacroCommand(string description) : ICommand
{
    private readonly List<ICommand> _commands = [];

    public string Description { get; } = description ?? "Macro";
    public int Count => _commands.Count;
    public IReadOnlyList<ICommand> Commands => _commands;

    public void Add(ICommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _commands.Add(command);
    }

    public void Do()
    {
        for (int i = 0; i < _commands.Count; i++)
        {
            _commands[i].Do();
        }
    }

    public void Undo()
    {
        for (int i = _commands.Count - 1; i >= 0; i--)
        {
            _commands[i].Undo();
        }
    }

    public bool TryMerge(ICommand nextCommand) => false;

    public string ToScript()
    {
        var sb = new StringBuilder();
        foreach (var cmd in _commands)
        {
            sb.AppendLine(cmd.ToScript());
        }
        return sb.ToString();
    }
}

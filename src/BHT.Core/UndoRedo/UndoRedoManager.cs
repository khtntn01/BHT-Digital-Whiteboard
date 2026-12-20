using BHT.Core.Models;

namespace BHT.Core.UndoRedo;

public interface IUndoableCommand
{
    string Description { get; }
    void Execute();
    void Undo();
}

public sealed class UndoRedoManager
{
    private readonly Stack<IUndoableCommand> _undoStack = new();
    private readonly Stack<IUndoableCommand> _redoStack = new();
    private const int MaxHistory = 200;

    public bool CanUndo => _undoStack.Count > 0;
    public bool CanRedo => _redoStack.Count > 0;
    public int UndoCount => _undoStack.Count;
    public int RedoCount => _redoStack.Count;

    public event EventHandler? HistoryChanged;

    public void ExecuteCommand(IUndoableCommand command)
    {
        command.Execute();
        _undoStack.Push(command);
        _redoStack.Clear();
        TrimHistory();
        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    public bool Undo()
    {
        if (_undoStack.Count == 0) return false;
        var cmd = _undoStack.Pop();
        cmd.Undo();
        _redoStack.Push(cmd);
        HistoryChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool Redo()
    {
        if (_redoStack.Count == 0) return false;
        var cmd = _redoStack.Pop();
        cmd.Execute();
        _undoStack.Push(cmd);
        HistoryChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void Clear()
    {
        _undoStack.Clear();
        _redoStack.Clear();
        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    private void TrimHistory()
    {
        if (_undoStack.Count <= MaxHistory) return;
        var items = _undoStack.ToArray();
        _undoStack.Clear();
        for (int i = MaxHistory - 1; i >= 0; i--)
            _undoStack.Push(items[i]);
    }
}

public sealed class AddStrokeCommand : IUndoableCommand
{
    private readonly BoardPage _page;
    private readonly StrokeData _stroke;

    public string Description => "Vẽ nét bút";

    public AddStrokeCommand(BoardPage page, StrokeData stroke)
    {
        _page = page;
        _stroke = stroke;
    }

    public void Execute()
    {
        if (!_page.Strokes.Any(s => s.Id == _stroke.Id))
            _page.Strokes.Add(_stroke);
        _page.ModifiedAtUtc = DateTime.UtcNow;
    }

    public void Undo()
    {
        _page.Strokes.RemoveAll(s => s.Id == _stroke.Id);
        _page.ModifiedAtUtc = DateTime.UtcNow;
    }
}

public sealed class ReplaceStrokesCommand : IUndoableCommand
{
    private readonly BoardPage _page;
    private readonly List<(int Index, StrokeData Stroke)> _removed;
    private readonly List<StrokeData> _added;

    public string Description { get; }

    public ReplaceStrokesCommand(
        BoardPage page,
        IEnumerable<StrokeData> toRemove,
        IEnumerable<StrokeData> toAdd,
        string description = "Chỉnh sửa nét bút")
    {
        _page = page;
        Description = description;
        var removeIds = new HashSet<Guid>(toRemove.Select(s => s.Id));
        _removed = new List<(int, StrokeData)>();
        for (int i = 0; i < page.Strokes.Count; i++)
        {
            if (removeIds.Contains(page.Strokes[i].Id))
                _removed.Add((i, page.Strokes[i]));
        }
        _added = toAdd.ToList();
    }

    public void Execute()
    {
        var removeIds = new HashSet<Guid>(_removed.Select(r => r.Stroke.Id));
        _page.Strokes.RemoveAll(s => removeIds.Contains(s.Id));
        foreach (var s in _added)
        {
            if (!_page.Strokes.Any(existing => existing.Id == s.Id))
                _page.Strokes.Add(s);
        }
        _page.ModifiedAtUtc = DateTime.UtcNow;
    }

    public void Undo()
    {
        var addedIds = new HashSet<Guid>(_added.Select(a => a.Id));
        _page.Strokes.RemoveAll(s => addedIds.Contains(s.Id));
        foreach (var (idx, stroke) in _removed.OrderBy(r => r.Index))
        {
            int insertAt = Math.Clamp(idx, 0, _page.Strokes.Count);
            _page.Strokes.Insert(insertAt, stroke);
        }
        _page.ModifiedAtUtc = DateTime.UtcNow;
    }
}

public sealed class AddElementCommand : IUndoableCommand
{
    private readonly BoardPage _page;
    private readonly BoardElement _element;

    public string Description { get; }

    public AddElementCommand(BoardPage page, BoardElement element, string description = "Thêm đối tượng")
    {
        _page = page;
        _element = element;
        Description = description;
    }

    public void Execute()
    {
        if (!_page.Elements.Any(e => e.Id == _element.Id))
            _page.Elements.Add(_element);
        _page.ModifiedAtUtc = DateTime.UtcNow;
    }

    public void Undo()
    {
        _page.Elements.RemoveAll(e => e.Id == _element.Id);
        _page.ModifiedAtUtc = DateTime.UtcNow;
    }
}

public sealed class RemoveElementsCommand : IUndoableCommand
{
    private readonly BoardPage _page;
    private readonly List<BoardElement> _elements;

    public string Description => "Xóa đối tượng";

    public RemoveElementsCommand(BoardPage page, IEnumerable<BoardElement> elements)
    {
        _page = page;
        _elements = elements.ToList();
    }

    public void Execute()
    {
        var ids = new HashSet<Guid>(_elements.Select(e => e.Id));
        _page.Elements.RemoveAll(e => ids.Contains(e.Id));
        _page.ModifiedAtUtc = DateTime.UtcNow;
    }

    public void Undo()
    {
        foreach (var el in _elements)
        {
            if (!_page.Elements.Any(e => e.Id == el.Id))
                _page.Elements.Add(el);
        }
        _page.ModifiedAtUtc = DateTime.UtcNow;
    }
}

public sealed class CompositeCommand : IUndoableCommand
{
    private readonly List<IUndoableCommand> _commands;
    public string Description { get; }

    public CompositeCommand(string description, IEnumerable<IUndoableCommand> commands)
    {
        Description = description;
        _commands = commands.ToList();
    }

    public void Execute()
    {
        foreach (var cmd in _commands)
            cmd.Execute();
    }

    public void Undo()
    {
        for (int i = _commands.Count - 1; i >= 0; i--)
            _commands[i].Undo();
    }
}

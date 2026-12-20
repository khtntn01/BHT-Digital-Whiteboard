using BHT.Core.Models;

namespace BHT.DocumentManager;

public static class PageManager
{
    public static BoardPage AddPage(BoardDocument doc, string? title = null)
    {
        var page = new BoardPage
        {
            Title = title ?? $"Trang {doc.Pages.Count + 1}",
            BackgroundStyle = doc.ActivePage.BackgroundStyle,
            CustomBackgroundColorHex = doc.ActivePage.CustomBackgroundColorHex
        };
        doc.Pages.Add(page);
        doc.ActivePageIndex = doc.Pages.Count - 1;
        doc.ModifiedAtUtc = DateTime.UtcNow;
        return page;
    }

    public static BoardPage DuplicateActivePage(BoardDocument doc)
    {
        var clone = doc.ActivePage.Clone();
        int insertIndex = doc.ActivePageIndex + 1;
        doc.Pages.Insert(insertIndex, clone);
        doc.ActivePageIndex = insertIndex;
        doc.ModifiedAtUtc = DateTime.UtcNow;
        return clone;
    }

    public static bool DeletePage(BoardDocument doc, int index)
    {
        if (doc.Pages.Count <= 1 || index < 0 || index >= doc.Pages.Count)
            return false;
        doc.Pages.RemoveAt(index);
        doc.ActivePageIndex = Math.Clamp(doc.ActivePageIndex, 0, doc.Pages.Count - 1);
        doc.ModifiedAtUtc = DateTime.UtcNow;
        return true;
    }

    public static bool MovePage(BoardDocument doc, int fromIndex, int toIndex)
    {
        if (fromIndex < 0 || fromIndex >= doc.Pages.Count ||
            toIndex < 0 || toIndex >= doc.Pages.Count ||
            fromIndex == toIndex)
            return false;

        var page = doc.Pages[fromIndex];
        doc.Pages.RemoveAt(fromIndex);
        doc.Pages.Insert(toIndex, page);
        doc.ActivePageIndex = toIndex;
        doc.ModifiedAtUtc = DateTime.UtcNow;
        return true;
    }

    public static void RenamePage(BoardDocument doc, int index, string newTitle)
    {
        if (index < 0 || index >= doc.Pages.Count || string.IsNullOrWhiteSpace(newTitle))
            return;
        doc.Pages[index].Title = newTitle.Trim();
        doc.ModifiedAtUtc = DateTime.UtcNow;
    }
}

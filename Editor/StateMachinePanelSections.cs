namespace Turian.Editor.StateMachine;

/// <summary>Draws the properties of one node in the State Machine panel.</summary>
/// <param name="gui">The panel's user interface.</param>
/// <param name="document">The open graph.</param>
/// <param name="view">Its view, which edits go through.</param>
/// <param name="node">The selected node.</param>
/// <returns>Whether it drew something.</returns>
public delegate bool StateMachinePanelSection(Gui gui, GraphWorkspaceDocument document, GraphDocumentView view,
    GraphNode node);

/// <summary>
/// The sections other bricks add to the State Machine panel, above what the panel draws for the selected node.
/// </summary>
public static class StateMachinePanelSections
{
    static readonly List<StateMachinePanelSection> sections = [];

    /// <summary>Adds a section.</summary>
    /// <param name="section">The section.</param>
    /// <returns>The registration; disposing it removes the section.</returns>
    public static IDisposable Add(StateMachinePanelSection section)
    {
        ArgumentNullException.ThrowIfNull(section);
        sections.Add(section);
        return new Registration(section);
    }

    /// <summary>A line of text in the panel's text color.</summary>
    /// <param name="gui">The panel's user interface.</param>
    /// <param name="text">The text.</param>
    public static void Label(Gui gui, string text)
    {
        ArgumentNullException.ThrowIfNull(gui);
        gui.DrawText(text, ThemeTokens.Current.Text(12), ThemeTokens.Current.Ink, centerInRect: false);
    }

    internal static bool Draw(Gui gui, GraphWorkspaceDocument document, GraphDocumentView view, GraphNode node)
    {
        var drawn = false;
        for (var i = 0; i < sections.Count; i++)
        {
            drawn |= sections[i](gui, document, view, node);
        }

        return drawn;
    }

    sealed class Registration(StateMachinePanelSection section) : IDisposable
    {
        public void Dispose() => sections.Remove(section);
    }
}

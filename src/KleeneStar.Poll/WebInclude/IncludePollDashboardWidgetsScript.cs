using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebInclude;

namespace KleeneStar.Poll.WebInclude
{
    /// <summary>
    /// Includes <c>Assets/js/widgets/poll.js</c>, the dashboard widget of the running polls,
    /// and the client translations it registers with.
    /// </summary>
    /// <remarks>
    /// Every page, like the core's widgets (<c>IncludeDashboardWidgetsScript</c>): the widgets
    /// register with the client registry before the controls of the page are built, and a
    /// board finds only the types registered by then.
    /// </remarks>
    [Asset("/assets/js/i18n/en.js")]
    [Asset("/assets/js/i18n/de.js")]
    [Asset("/assets/js/widgets/poll.js")]
    public sealed class IncludePollDashboardWidgetsScript : IInclude
    {
    }
}

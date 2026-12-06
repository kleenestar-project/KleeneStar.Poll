using KleeneStar.Core;
using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebDashboard;
using KleeneStar.Poll.WebManager;
using KleeneStar.Poll.WebPoll;
using System;
using System.Collections.Generic;
using System.Linq;

namespace KleeneStar.Poll.WebDashboard
{
    /// <summary>
    /// The running polls of the board's workspaces - the next deadline first - and whether the
    /// reader has voted in each, so a team sees where its say is still missing.
    /// </summary>
    /// <remarks>
    /// Settings: <c>limit</c>, the number of polls (1 to 20, 5 by default), and
    /// <c>unvoted</c>, whether only the polls the reader has not voted in are shown. The polls
    /// are read in the board's workspaces whatever kind the board stands for, through
    /// <see cref="IPollManager.GetRunning"/>, which keeps to what the reader may see.
    /// </remarks>
    public sealed class RunningPollsWidget : IDashboardWidget
    {
        /// <summary>
        /// Gets the type id of the widget.
        /// </summary>
        public string Key => "kleenestar_poll_running";

        /// <summary>
        /// Gets the position of the widget in the add menu: after the core's widgets.
        /// </summary>
        public int Order => 200;

        /// <summary>
        /// Computes the list of polls.
        /// </summary>
        /// <param name="context">The board, the reader and the settings.</param>
        /// <returns>The list.</returns>
        public DashboardWidgetData Load(DashboardWidgetContext context)
        {
            var limit = context.Number("limit", 5, 1, 20);
            var unvoted = context.Flag("unvoted");
            var zone = PollRequest.Zone(context.Request);
            var culture = context.Culture;
            var running = new List<(RunningPoll Poll, string Workspace)>();

            foreach (var workspace in context.Workspaces.Where(x => PollAuthorization.MayRead(x, context.Request)))
            {
                // the voted ones are left out afterwards, so a workspace may need more than the limit
                var polls = PollHub.PollManager.GetRunning(workspace, context.IdentityId, context.Now, unvoted ? limit * 5 : limit);

                running.AddRange(polls
                    .Where(x => !unvoted || !x.Voted)
                    .Select(x => (x, context.SpansWorkspaces ? workspace.Name : null)));
            }

            var items = running
                .OrderBy(x => x.Poll.Poll.Deadline ?? DateTime.MaxValue)
                .ThenByDescending(x => x.Poll.Object.Created)
                .Take(limit)
                .Select(x =>
                {
                    var entity = x.Poll.Object;
                    var poll = x.Poll.Poll;
                    var type = PollHub.PollTypeManager.Resolve(poll.Type);
                    var deadline = poll.Deadline is DateTime d
                        ? context.Translate("kleenestar.poll:running.until", PollTime.ToLocal(d, zone).ToString("g", culture))
                        : context.Translate("kleenestar.poll:running.open");
                    var soon = poll.Deadline is DateTime due && due - context.Now < TimeSpan.FromDays(1);

                    return new DashboardWidgetItem
                    {
                        Title = string.IsNullOrWhiteSpace(entity.Summary) ? entity.Key : entity.Summary,
                        Uri = context.Link(entity),
                        Icon = ObjectIcon.Uri(entity),
                        Meta = string.Join(" · ", new[]
                        {
                            type is null ? null : context.Translate(type.Label),
                            deadline,
                            x.Workspace
                        }.Where(s => !string.IsNullOrWhiteSpace(s))),
                        Badge = x.Poll.Voted
                            ? context.Translate("kleenestar.poll:running.voted")
                            : context.Translate("kleenestar.poll:dashboard.widget.running.open"),
                        Tone = x.Poll.Voted ? "success" : soon ? "warning" : "primary"
                    };
                })
                .ToList();

            return DashboardWidgetData.List(items, context.Translate(unvoted
                ? "kleenestar.poll:dashboard.widget.running.allvoted"
                : "kleenestar.poll:running.none"));
        }
    }
}

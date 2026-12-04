using KleeneStar.Core.WebDashboard;
using KleeneStar.Model.Entities;
using KleeneStar.Poll.WebDashboard;
using KleeneStar.Poll.WebPoll;
using ObjectEntity = KleeneStar.Model.Entities.Object;
using PollEntity = KleeneStar.Model.Entities.Poll;

namespace KleeneStar.Poll.Test.WebDashboard
{
    /// <summary>
    /// Tests the dashboard widget of the running polls (<see cref="RunningPollsWidget"/>): it
    /// lists the running polls of the board's workspaces, the next deadline first, tells the
    /// reader where they voted, and on request leaves those out.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestRunningPollsWidget
    {
        private static readonly Guid WorkspaceId = Guid.Parse("B0120000-0000-4000-8000-000000000001");
        private static readonly Guid OtherWorkspaceId = Guid.Parse("B0120000-0000-4000-8000-000000000002");
        private static readonly Guid ClassId = Guid.Parse("B0120000-0000-4000-8000-000000000003");
        private static readonly Guid OtherClassId = Guid.Parse("B0120000-0000-4000-8000-000000000004");
        private static readonly Guid AliceId = Guid.Parse("B0120000-0000-4000-8000-000000000005");

        /// <summary>
        /// Seeds two workspaces with a poll class each and one account.
        /// </summary>
        /// <param name="database">The per-test in-memory database name.</param>
        /// <returns>The workspace the board stands for.</returns>
        private static Workspace Seed(string database)
        {
            PollHubFixture.Initialize(database);

            using var db = PollHubFixture.CreateDbContext(database);

            var workspace = new Workspace { Id = WorkspaceId, Key = "TEAM", Name = "Team", State = WorkspaceState.Active };

            db.Workspaces.Add(workspace);
            db.Workspaces.Add(new Workspace { Id = OtherWorkspaceId, Key = "OPS", Name = "Operations", State = WorkspaceState.Active });
            db.Classes.Add(new Class { Id = ClassId, Name = "Poll", WorkspaceId = WorkspaceId, Kind = ObjectKind.Poll });
            db.Classes.Add(new Class { Id = OtherClassId, Name = "Poll", WorkspaceId = OtherWorkspaceId, Kind = ObjectKind.Poll });
            db.Identities.Add(new Identity { Id = AliceId, Name = "Alice", UserName = "alice", Email = "alice@example.com", PasswordHash = "x" });
            db.SaveChanges();

            return workspace;
        }

        /// <summary>
        /// Creates a decision poll with two options.
        /// </summary>
        private static (Guid Id, IReadOnlyList<PollOption> Options) Create(string database, Guid workspaceId, string summary, Action<PollEntity> configure = null)
        {
            var id = Guid.NewGuid();

            using (var db = PollHubFixture.CreateDbContext(database))
            {
                db.Objects.Add(new ObjectEntity(id)
                {
                    Key = "P-" + Random.Shared.Next(1000, 99999),
                    Summary = summary,
                    WorkspaceId = workspaceId,
                    ClassId = workspaceId == WorkspaceId ? ClassId : OtherClassId,
                    Kind = ObjectKind.Poll,
                    State = WorkspaceState.Active,
                    Created = DateTime.UtcNow,
                    Updated = DateTime.UtcNow
                });
                db.SaveChanges();
            }

            var poll = new PollEntity { ObjectId = id, Type = DecisionPollType.TypeKey, TimeZone = "UTC" };
            configure?.Invoke(poll);
            PollHub.PollManager.SavePoll(poll);

            var options = PollHub.PollManager.SetOptions(id, [new PollOption { Text = "A" }, new PollOption { Text = "B" }]);

            return (id, options);
        }

        /// <summary>
        /// Builds the context of the board of the workspace, read by Alice.
        /// </summary>
        private static DashboardWidgetContext Board(Workspace workspace, Dictionary<string, string> settings)
        {
            return new DashboardWidgetContext
            {
                Workspaces = [workspace],
                Kind = ObjectKind.Issue,
                IdentityId = AliceId,
                Link = x => "/" + x.Key,
                Settings = new Dictionary<string, string>(settings, StringComparer.OrdinalIgnoreCase)
            };
        }

        /// <summary>
        /// The running polls of the workspace are listed, the next deadline first, with whether
        /// the reader voted; polls of another workspace are not.
        /// </summary>
        [Fact]
        public void ListsTheRunningPollsOfTheBoard()
        {
            // arrange
            var database = nameof(ListsTheRunningPollsOfTheBoard);
            var workspace = Seed(database);
            var (open, options) = Create(database, WorkspaceId, "Lunch");
            Create(database, WorkspaceId, "Offsite", x => x.Deadline = DateTime.UtcNow.AddHours(3));
            Create(database, OtherWorkspaceId, "Elsewhere");
            PollHub.PollManager.Vote(open, AliceId, new Dictionary<Guid, PollAnswer> { [options[0].Id] = PollAnswer.Yes });

            // act
            var data = new RunningPollsWidget().Load(Board(workspace, []));

            // validation
            Assert.Equal(DashboardWidgetData.ListShape, data.Shape);
            Assert.Equal(["Offsite", "Lunch"], data.Items.Select(x => x.Title));
            Assert.Equal(["warning", "success"], data.Items.Select(x => x.Tone));
        }

        /// <summary>
        /// On request, only the polls the reader has not voted in are listed.
        /// </summary>
        [Fact]
        public void LeavesOutThePollsVotedIn()
        {
            // arrange
            var database = nameof(LeavesOutThePollsVotedIn);
            var workspace = Seed(database);
            var (voted, options) = Create(database, WorkspaceId, "Lunch");
            Create(database, WorkspaceId, "Offsite");
            PollHub.PollManager.Vote(voted, AliceId, new Dictionary<Guid, PollAnswer> { [options[0].Id] = PollAnswer.Yes });

            // act
            var data = new RunningPollsWidget().Load(Board(workspace, new() { ["unvoted"] = "true" }));

            // validation
            Assert.Equal("Offsite", Assert.Single(data.Items).Title);
        }
    }
}

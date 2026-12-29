using KleeneStar.Core.WebContent;
using KleeneStar.Core.WebManager;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using WebExpress.WebCore.WebMessage;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Poll.WebPoll
{
    /// <summary>
    /// Lets a poll be created by a caller that has no dialog, such as the MCP server, under the
    /// rules of the dialog.
    /// </summary>
    public sealed partial class PollCreator : IObjectKindCreator
    {
        private const string Type = "type";
        private const string Options = "options";
        private const string MultipleChoice = "multipleChoice";
        private const string AllowMaybe = "allowMaybe";
        private const string Anonymous = "anonymous";
        private const string HideResults = "hideResults";
        private const string Deadline = "deadline";
        private const string Zone = "timeZone";

        // days as the options are written and answered here, whatever the language of the caller
        private static readonly CultureInfo _culture = Culture();

        /// <summary>
        /// Gets the persisted kind key of polls.
        /// </summary>
        public string Kind => ObjectKind.Poll;

        /// <summary>
        /// Gets what is created.
        /// </summary>
        public string Description => "Creates a poll in a workspace: a schedule poll finds a date that suits everybody, a decision lets people choose among options. "
            + "The summary is the question. It takes votes at once.";

        /// <summary>
        /// Gets the arguments a poll takes: its type, options, rules and deadline. The types are
        /// read anew, because plugins bring further ones.
        /// </summary>
        public IReadOnlyList<ObjectArgument> Arguments =>
        [
            new(Type, ObjectArgumentType.Text, "What is voted on: 'schedule' for proposed dates, 'decision' for choices.", true, [.. PollHub.PollTypeManager.Types.Select(x => x.Key)]),
            new(Options, ObjectArgumentType.List, $"The options, at most {PollOptionText.MaxOptions}. A decision takes at least two texts. A schedule takes dates, written as "
                + "'2027-01-15 14:00 - 15:30', '2027-01-15 14:00', '2027-01-15' or '2027-01-15 - 2027-01-17', each optionally with a remark after a bar: '2027-01-15 14:00 | room 4'.", true),
            new(MultipleChoice, ObjectArgumentType.Flag, "Decision: whether several options may be chosen."),
            new(AllowMaybe, ObjectArgumentType.Flag, "Schedule: whether 'if need be' may be answered. True when left out."),
            new(Anonymous, ObjectArgumentType.Flag, "Whether the results show counts only and no names."),
            new(HideResults, ObjectArgumentType.Flag, "Whether the results stay hidden until the poll is closed."),
            new(Deadline, ObjectArgumentType.Text, $"When voting ends: {ObjectArgumentTime.Notation}, or a day (2027-01-15) for its end. Without it the poll is closed by hand."),
            new(Zone, ObjectArgumentType.Text, "The time zone of the dates and the deadline, for example Europe/Berlin. The caller's own when left out.")
        ];

        /// <summary>
        /// Checks the type, the options and the deadline.
        /// </summary>
        /// <param name="arguments">The arguments.</param>
        /// <param name="request">The request.</param>
        /// <param name="identityId">Who creates the poll.</param>
        /// <returns>What writes the settings and the options.</returns>
        /// <exception cref="ObjectWriteException">An argument is refused.</exception>
        public Func<ObjectEntity, object> Prepare(IObjectArguments arguments, IRequest request, Guid identityId)
        {
            var type = PollHub.PollTypeManager.GetType(arguments.Text(Type)) ?? throw new ObjectWriteException($"There is no poll type '{arguments.Text(Type)}'.");
            var zone = ObjectArgumentTime.Zone(arguments, Zone, PollHub.PollManager.GetDisplayZone(identityId));
            var draft = new PollDraft
            {
                Type = type,
                Zone = zone,
                Options = ReadOptions(arguments.List(Options), type, zone),
                MultipleChoice = arguments.Flag(MultipleChoice),
                AllowMaybe = arguments.Flag(AllowMaybe, true),
                Anonymous = arguments.Flag(Anonymous),
                HideResults = arguments.Flag(HideResults),
                Deadline = ReadDeadline(arguments, zone)
            };

            return entity =>
            {
                PollObjects.Configure(entity, draft);

                return new
                {
                    type = type.Key,
                    options = PollHub.PollManager.GetOptions(entity.Id).Select(x => PollOptionText.Write(x, zone, _culture)).ToList(),
                    deadline = draft.Deadline?.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
                    timeZone = zone.Id
                };
            };
        }

        /// <summary>
        /// Reads the options.
        /// </summary>
        /// <param name="texts">The options as given.</param>
        /// <param name="type">The type of the poll.</param>
        /// <param name="zone">The zone of proposed dates.</param>
        /// <returns>The options.</returns>
        private static IReadOnlyList<PollOption> ReadOptions(IEnumerable<string> texts, IPollType type, TimeZoneInfo zone)
        {
            // the dialog reads one option per line, so an option must not bring lines of its own
            var lines = texts.Select(x => x.ReplaceLineEndings(" ")).ToList();
            var unread = new List<string>();

            if (type.Dated)
            {
                lines = [.. lines.Select(x => IsoSeparator().Replace(x, "$1 $2"))];

                // the dialog also takes days the way the reader writes them, which nobody could tell
                // apart here: 03/04/2027 is a day in March or in April
                unread.AddRange(lines.Where(x => !IsoOption().IsMatch(x)));
            }

            var options = unread.Count > 0
                ? []
                : PollOptionText.Parse(string.Join('\n', lines), type.Dated, zone, _culture, TimeSpan.FromMinutes(PollHub.Settings.DefaultDuration), unread);

            if (unread.Count > 0)
            {
                throw new ObjectWriteException($"These options cannot be read: {string.Join("; ", unread.Take(5))}. "
                    + (type.Dated ? "Write a date as '2027-01-15 14:00 - 15:30' or '2027-01-15'; the end must not lie before the start." : $"An option has at most {PollOptionText.MaxText} characters."));
            }

            if (options.Count > PollOptionText.MaxOptions)
            {
                throw new ObjectWriteException($"A poll takes at most {PollOptionText.MaxOptions} options.");
            }

            return options.Count >= PollForm.MinOptions(type)
                ? options
                : throw new ObjectWriteException($"A poll of the type '{type.Key}' needs at least {PollForm.MinOptions(type)} different option(s).");
        }

        /// <summary>
        /// Reads when voting ends.
        /// </summary>
        /// <param name="arguments">The arguments.</param>
        /// <param name="zone">The zone.</param>
        /// <returns>The deadline in UTC, or <see langword="null"/>.</returns>
        private static DateTime? ReadDeadline(IObjectArguments arguments, TimeZoneInfo zone)
        {
            if (ObjectArgumentTime.Read(arguments, Deadline) is not { } given)
            {
                return null;
            }

            // a day ends with its last minute, as in the dialog
            var value = given.HasTime ? given.Value : given.Value.Add(new TimeSpan(23, 59, 0));
            var deadline = value.Kind == DateTimeKind.Utc ? value : PollTime.ToUtc(value, zone);

            return deadline > DateTime.UtcNow ? deadline : throw new ObjectWriteException("The deadline has to lie ahead.");
        }

        /// <summary>
        /// Returns the culture whose days are written as 2027-01-15.
        /// </summary>
        /// <returns>The culture.</returns>
        private static CultureInfo Culture()
        {
            var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();

            culture.DateTimeFormat.ShortDatePattern = "yyyy-MM-dd";

            return CultureInfo.ReadOnly(culture);
        }

        [GeneratedRegex(@"([0-9]{4}-[0-9]{2}-[0-9]{2})T([0-9]{2}:[0-9]{2})")]
        private static partial Regex IsoSeparator();

        [GeneratedRegex(@"^\s*[0-9]{4}-[0-9]{2}-[0-9]{2}(\s+[0-9]{1,2}:[0-9]{2}(\s*[-\u2013]\s*([0-9]{4}-[0-9]{2}-[0-9]{2}\s+)?[0-9]{1,2}:[0-9]{2})?|\s+[-\u2013]\s+[0-9]{4}-[0-9]{2}-[0-9]{2})?\s*(\|.*)?$")]
        private static partial Regex IsoOption();
    }
}

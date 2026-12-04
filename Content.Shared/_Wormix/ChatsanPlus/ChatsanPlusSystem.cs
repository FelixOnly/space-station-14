using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Content.Shared.Chat;
using Robust.Shared.Serialization.Markdown;
using Robust.Shared.Serialization.Markdown.Mapping;
using Robust.Shared.Serialization.Markdown.Sequence;
using Robust.Shared.Serialization.Markdown.Value;

namespace Content.Shared._Wormix.ChatsanPlus;

public static class ChatsanPlusSystem
{
    public record Short
    {
        public required string Trigger { get; set; }
        public required string Reaction { get; set; }
        public ChatSelectChannel Channel { get; set; }
    }

    public static readonly List<Short> BasicShorts = new()
    {
        new Short { Trigger = "гв",  Reaction = "глав врач",                 Channel = ChatSelectChannel.Local },
        new Short { Trigger = "гву", Reaction = "глав врачу",                 Channel = ChatSelectChannel.Local },
        new Short { Trigger = "гва", Reaction = "глав врача",                 Channel = ChatSelectChannel.Local },
        new Short { Trigger = "км",  Reaction = "квартирмейстер",             Channel = ChatSelectChannel.Local },
        new Short { Trigger = "кэп", Reaction = "капитан",                    Channel = ChatSelectChannel.Local },
        new Short { Trigger = "гсб", Reaction = "глава службы безопасности",  Channel = ChatSelectChannel.Local },
        new Short { Trigger = "хос", Reaction = "глава службы безопасности",  Channel = ChatSelectChannel.Local },
        new Short { Trigger = "сщ",  Reaction = "синий щит",                  Channel = ChatSelectChannel.Local },
        new Short { Trigger = "осщ", Reaction = "офицер синий щит",           Channel = ChatSelectChannel.Local },
        new Short { Trigger = ")",   Reaction = "улыбается",                  Channel = ChatSelectChannel.Emotes },
        new Short { Trigger = "(",   Reaction = "хмурится",                   Channel = ChatSelectChannel.Emotes },
    };

    // Distinguishes "user saved an empty list" from "archive not configured yet":
    // an empty string would re-seed BasicShorts on every options open.
    public const string EmptyArchive = ";";

    public static string Serialize(List<Short> list)
    {
        var sb = new StringBuilder();

        foreach (var s in list)
        {
            sb.Append("- Trigger: ").AppendLine(Quote(s.Trigger));
            sb.Append("  Reaction: ").AppendLine(Quote(s.Reaction));
            sb.Append("  Channel: ").Append((int) s.Channel).AppendLine();
        }

        return sb.ToString();
    }

    // YamlStream.Save unexpectedly emits anchors for multi-entry sequences,
    // which DataNodeParser rejects; hand-rolled emission stays deterministic.
    // Parsing is still done by the engine's DataNodeParser.
    // shortcut: control chars other than \n\r\t are not escaped; LineEdit can't produce them.
    private static string Quote(string text)
    {
        var sb = new StringBuilder(text.Length + 2);
        sb.Append('"');

        foreach (var c in text)
        {
            switch (c)
            {
                case '"':
                    sb.Append("\\\"");
                    break;
                case '\\':
                    sb.Append("\\\\");
                    break;
                case '\n':
                    sb.Append("\\n");
                    break;
                case '\r':
                    sb.Append("\\r");
                    break;
                case '\t':
                    sb.Append("\\t");
                    break;
                default:
                    sb.Append(c);
                    break;
            }
        }

        sb.Append('"');
        return sb.ToString();
    }

    public static List<Short> Deserialize(string data)
    {
        var result = new List<Short>();

        if (string.IsNullOrWhiteSpace(data))
            return result;

        // Some underlying parse exceptions are not sandbox-whitelisted, so only a bare Exception can be caught here.
        try
        {
            var root = DataNodeParser.ParseYamlStream(new StringReader(data)).FirstOrDefault()?.Root;

            if (root is not SequenceDataNode sequence)
                return result;

            foreach (var node in sequence.Sequence)
            {
                if (node is not MappingDataNode mapping)
                    continue;

                if (!mapping.TryGet<ValueDataNode>("Trigger", out var triggerNode) ||
                    !mapping.TryGet<ValueDataNode>("Reaction", out var reactionNode) ||
                    !mapping.TryGet<ValueDataNode>("Channel", out var channelNode))
                    continue;

                // Broken config must not crash message sending: fall back to Local.
                if (!int.TryParse(channelNode.Value, out var channel))
                    channel = (int) ChatSelectChannel.Local;

                // Shorts only support Local and Emotes; anything else falls back to Local.
                if (channel != (int) ChatSelectChannel.Emotes)
                    channel = (int) ChatSelectChannel.Local;

                result.Add(new Short
                {
                    Trigger = triggerNode.Value ?? string.Empty,
                    Reaction = reactionNode.Value ?? string.Empty,
                    Channel = (ChatSelectChannel) channel
                });
            }
        }
        catch (Exception)
        {
            return new List<Short>();
        }

        return result;
    }
}

public sealed class ChatsanPlusApplier
{
    private readonly Dictionary<string, string> _reactions = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<(Regex Exact, string Reaction)> _emotes = new();
    private readonly Regex? _wordRegex;

    private ChatsanPlusApplier(
        Dictionary<string, string> reactions,
        List<(Regex Exact, string Reaction)> emotes,
        Regex? wordRegex)
    {
        _reactions = reactions;
        _emotes = emotes;
        _wordRegex = wordRegex;
    }

    public static ChatsanPlusApplier Build(IReadOnlyList<ChatsanPlusSystem.Short> shorts)
    {
        var reactions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var emotes = new List<(Regex Exact, string Reaction)>();
        var wordPatterns = new List<string>();

        foreach (var s in shorts)
        {
            if (s.Channel == ChatSelectChannel.Emotes)
            {
                emotes.Add((
                    new Regex($@"^\s*{Regex.Escape(s.Trigger)}\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
                    s.Reaction));
                continue;
            }

            // Empty trigger from a broken config would match everywhere; skip it.
            // Duplicate trigger: the first one wins.
            if (s.Trigger.Length == 0 || reactions.ContainsKey(s.Trigger))
                continue;

            reactions.Add(s.Trigger, s.Reaction);
            wordPatterns.Add(Regex.Escape(s.Trigger));
        }

        Regex? wordRegex = null;
        if (wordPatterns.Count > 0)
        {
            wordRegex = new Regex(
                $@"(?<!\p{{L}})(?:{string.Join("|", wordPatterns)})(?!\p{{L}})",
                RegexOptions.IgnoreCase | RegexOptions.Compiled);
        }

        return new ChatsanPlusApplier(reactions, emotes, wordRegex);
    }

    /// <summary>
    ///     Applies shorts to a chat message. Returns the resulting text and
    ///     whether it must be sent as an emote (exact emote-trigger match).
    /// </summary>
    public (string Text, bool IsEmote) Apply(string text)
    {
        foreach (var (exact, reaction) in _emotes)
        {
            if (exact.IsMatch(text))
                return (reaction, true);
        }

        if (_wordRegex == null)
            return (text, false);

        // Single pass: later triggers cannot match inside earlier reactions.
        return (_wordRegex.Replace(text, m => _reactions[m.Value]), false);
    }
}

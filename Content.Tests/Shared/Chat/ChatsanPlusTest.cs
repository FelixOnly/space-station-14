using System.Collections.Generic;
using Content.Shared._Wormix.ChatsanPlus;
using static Content.Shared._Wormix.ChatsanPlus.ChatsanPlusSystem;
using Content.Shared.Chat;
using NUnit.Framework;

namespace Content.Tests.Shared.Chat;

public sealed class ChatsanPlusTest
{
    [Test]
    public void RoundTripsSpecialCharacters()
    {
        var shorts = new List<Short>
        {
            new() { Trigger = "гв", Reaction = "глав врач", Channel = ChatSelectChannel.Local },
            new() { Trigger = "~;\\", Reaction = "a;b~c", Channel = ChatSelectChannel.Emotes },
        };

        var serialized = ChatsanPlusSystem.Serialize(shorts);
        var restored = ChatsanPlusSystem.Deserialize(serialized);

        Assert.That(restored, Has.Count.EqualTo(2));
        Assert.That(restored[0].Trigger, Is.EqualTo("гв"));
        Assert.That(restored[0].Reaction, Is.EqualTo("глав врач"));
        Assert.That(restored[0].Channel, Is.EqualTo(ChatSelectChannel.Local));
        Assert.That(restored[1].Trigger, Is.EqualTo("~;\\"));
        Assert.That(restored[1].Reaction, Is.EqualTo("a;b~c"));
        Assert.That(restored[1].Channel, Is.EqualTo(ChatSelectChannel.Emotes));
    }

    [Test]
    public void DeserializesEmptyAndNullToEmptyList()
    {
        Assert.That(ChatsanPlusSystem.Deserialize(""), Is.Empty);
        Assert.That(ChatsanPlusSystem.Deserialize("   "), Is.Empty);
        Assert.That(ChatsanPlusSystem.Deserialize(null!), Is.Empty);
    }

    [Test]
    public void MalformedEntriesDoNotThrowAndFallBackToLocal()
    {
        // Not a YAML sequence at all.
        Assert.That(ChatsanPlusSystem.Deserialize("a~b"), Is.Empty);

        // Sequence of non-mappings -> entries skipped.
        Assert.That(ChatsanPlusSystem.Deserialize("[a, b]"), Is.Empty);

        // Unparseable channel -> falls back to Local instead of throwing.
        var result = ChatsanPlusSystem.Deserialize("[{Trigger: a, Reaction: b, Channel: xx}]");

        Assert.That(result, Has.Count.EqualTo(1));
        Assert.That(result[0].Trigger, Is.EqualTo("a"));
        Assert.That(result[0].Reaction, Is.EqualTo("b"));
        Assert.That(result[0].Channel, Is.EqualTo(ChatSelectChannel.Local));

        // Out-of-range channel number -> falls back to Local too.
        Assert.That(ChatsanPlusSystem.Deserialize("[{Trigger: a, Reaction: b, Channel: 5}]")[0].Channel, Is.EqualTo(ChatSelectChannel.Local));

        // Missing Channel -> entry skipped (same as wrong part count in the old format).
        Assert.That(ChatsanPlusSystem.Deserialize("[{Trigger: a, Reaction: b}]"), Is.Empty);
    }

    [Test]
    public void DeserializeTreatsSentinelAsEmptyList()
    {
        Assert.That(ChatsanPlusSystem.Deserialize(ChatsanPlusSystem.EmptyArchive), Is.Empty);
    }

    [Test]
    public void ApplyReplacesWholeWordsCaseInsensitive()
    {
        var applier = ChatsanPlusApplier.Build(new List<Short>
        {
            new() { Trigger = "гв", Reaction = "глав врач", Channel = ChatSelectChannel.Local },
        });

        var (applied, isEmote) = applier.Apply("позови ГВ сюда");

        Assert.That(applied, Is.EqualTo("позови глав врач сюда"));
        Assert.That(isEmote, Is.False);

        // Letter after the trigger -> not a whole word, no replacement.
        Assert.That(applier.Apply("гвs").Text, Is.EqualTo("гвs"));

        // Digit before the trigger is not a letter -> replaced.
        Assert.That(applier.Apply("2гв").Text, Is.EqualTo("2глав врач"));
    }

    [Test]
    public void ApplyEmoteExactMatch()
    {
        var applier = ChatsanPlusApplier.Build(new List<Short>
        {
            new() { Trigger = ")", Reaction = "улыбается", Channel = ChatSelectChannel.Emotes },
        });

        var (applied, isEmote) = applier.Apply(")");

        Assert.That(applied, Is.EqualTo("улыбается"));
        Assert.That(isEmote, Is.True);

        var (notEmote, isEmote2) = applier.Apply("привет)");

        Assert.That(notEmote, Is.EqualTo("привет)"));
        Assert.That(isEmote2, Is.False);
    }

    [Test]
    public void ApplyDoesNotCascade()
    {
        var applier = ChatsanPlusApplier.Build(new List<Short>
        {
            new() { Trigger = "врач", Reaction = "X", Channel = ChatSelectChannel.Local },
            new() { Trigger = "гв", Reaction = "глав врач", Channel = ChatSelectChannel.Local },
        });

        Assert.That(applier.Apply("гв").Text, Is.EqualTo("глав врач"));
    }

    [Test]
    public void ApplyOverlappingTriggersTakeLookaroundMatch()
    {
        var applier = ChatsanPlusApplier.Build(new List<Short>
        {
            new() { Trigger = "гв", Reaction = "глав врач", Channel = ChatSelectChannel.Local },
            new() { Trigger = "гву", Reaction = "глав врачу", Channel = ChatSelectChannel.Local },
        });

        Assert.That(applier.Apply("гву").Text, Is.EqualTo("глав врачу"));
    }

    [Test]
    public void ApplyWithEmptyShortsReturnsTextUnchanged()
    {
        var applier = ChatsanPlusApplier.Build(new List<Short>());

        Assert.That(applier.Apply("как есть"), Is.EqualTo(("как есть", false)));
    }
}

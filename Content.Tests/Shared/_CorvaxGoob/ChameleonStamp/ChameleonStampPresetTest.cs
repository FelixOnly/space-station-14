using System;
using System.IO;
using Content.Shared.Paper;
using Robust.Shared.GameObjects;
using Content.Shared._CorvaxGoob.ChameleonStamp;
using NUnit.Framework;
using Robust.Shared.IoC;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Manager;

namespace Content.Tests.Shared._CorvaxGoob.ChameleonStamp;

[TestFixture, TestOf(typeof(SharedChameleonStampSystem))]
public sealed class ChameleonStampPresetTest : ContentUnitTest
{
    private const string PROTOTYPES = @"
- type: entity
  id: TestChameleonStamp
  components:
  - type: Stamp

- type: entity
  id: TestChameleonNotStamp
";

    // Content component auto-registration does not run in unit tests.
    protected override Type[] ExtraComponents => new[] { typeof(StampComponent) };

    private TestChameleonStampSystem _system = default!;

    private sealed class TestChameleonStampSystem : SharedChameleonStampSystem
    {
        public void InitPresets() => UpdatePresets();
    }

    [OneTimeSetUp]
    public void SetUp()
    {
        IoCManager.Resolve<ISerializationManager>().Initialize();
        var prototypeManager = IoCManager.Resolve<IPrototypeManager>();
        prototypeManager.Initialize();
        prototypeManager.LoadFromStream(new StringReader(PROTOTYPES));
        prototypeManager.ResolveResults();

        _system = new TestChameleonStampSystem();
        IoCManager.InjectDependencies(_system);
        _system.InitPresets();
    }

    [Test]
    public void ValidatePreset_AcceptsStampPrototype()
    {
        Assert.That(_system.ValidatePreset("TestChameleonStamp", out var proto, out var stamp), Is.True);
        Assert.That(proto, Is.Not.Null);
        Assert.That(stamp, Is.Not.Null);
    }

    [Test]
    public void ValidatePreset_RejectsPrototypeWithoutStamp()
    {
        Assert.That(_system.ValidatePreset("TestChameleonNotStamp", out _, out _), Is.False);
    }

    [Test]
    public void ValidatePreset_RejectsUnknownPrototype()
    {
        Assert.That(_system.ValidatePreset("NoSuchStampExists", out _, out _), Is.False);
    }
}

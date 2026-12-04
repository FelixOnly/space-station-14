#nullable enable
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.IntegrationTests.Utility;
using Content.Shared._EinsteinEngines.HeightAdjust;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Preferences;
using Content.Shared.Sprite;
using Robust.Shared.Enums;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Reflection;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Serialization.Markdown;
using YamlDotNet.RepresentationModel;

namespace Content.IntegrationTests.Tests.Humanoid;

public sealed class HeightWidthScaleTests : GameTest
{
    private static readonly EntProtoId BaseSpecies = "MobHuman";
    private static readonly ProtoId<SpeciesPrototype> TestSpecies = "Human";

    private static readonly string[] _species = GameDataScrounger.PrototypesOfKind<SpeciesPrototype>();

    [SidedDependency(Side.Server)] private HumanoidProfileSystem _humanoidProfile = default!;
    [SidedDependency(Side.Server)] private SharedScaleVisualsSystem _scaleVisuals = default!;

    [Test]
    [TestOf(typeof(SpeciesPrototype))]
    [TestCaseSource(nameof(_species))]
    [Description("Tests that every species declares ordered height/width scale bounds and positive averages.")]
    public async Task SpeciesHeightWidthScalesValid(string species)
    {
        await Server.WaitAssertion(() =>
        {
            var proto = SProtoMan.Index<SpeciesPrototype>(species);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(proto.MinHeightScale, Is.LessThanOrEqualTo(proto.DefaultHeightScale));
                Assert.That(proto.DefaultHeightScale, Is.LessThanOrEqualTo(proto.MaxHeightScale));
                Assert.That(proto.MinWidthScale, Is.LessThanOrEqualTo(proto.DefaultWidthScale));
                Assert.That(proto.DefaultWidthScale, Is.LessThanOrEqualTo(proto.MaxWidthScale));
                Assert.That(proto.AverageHeight, Is.GreaterThan(0f));
                Assert.That(proto.AverageWidth, Is.GreaterThan(0f));
            }
        });
    }

    [Test]
    [TestOf(typeof(HumanoidProfileComponent))]
    [Description("Tests that applying a profile with extreme height/width values clamps to the species scale range.")]
    public async Task HeightWidthClampedOnApply()
    {
        await Server.WaitAssertion(() =>
        {
            var body = SSpawn(BaseSpecies);
            var proto = SProtoMan.Index<SpeciesPrototype>(TestSpecies);

            var profile = new HumanoidCharacterProfile()
                .WithHeight(999f)
                .WithWidth(0.001f);

            _humanoidProfile.ApplyProfileTo(body, profile);

            var comp = SComp<HumanoidProfileComponent>(body);
            var scale = _scaleVisuals.GetSpriteScale(body);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(comp.Height, Is.EqualTo(proto.MaxHeightScale));
                Assert.That(comp.Width, Is.EqualTo(proto.MinWidthScale));
                Assert.That(scale.X, Is.EqualTo(proto.MinWidthScale).Within(0.0001f));
                Assert.That(scale.Y, Is.EqualTo(proto.MaxHeightScale).Within(0.0001f));
            }
        });
    }

    [Test]
    [TestOf(typeof(HumanoidProfileSystem)), TestOf(typeof(HeightAdjustSystem))]
    [Description("Tests that SetHeightCm/SetWidthCm convert centimeters to a multiplier via the species average and clamp out-of-range values.")]
    public async Task SetHeightCmWidthCmConvertsAndClamps()
    {
        await Server.WaitAssertion(() =>
        {
            var body = SSpawn(BaseSpecies);
            var proto = SProtoMan.Index<SpeciesPrototype>(TestSpecies);
            var listener = Server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<HeightAdjustListenerTestSystem>();
            listener.Last = null;

            // Exact conversion: cm / AverageHeight stays within the clamp range.
            _humanoidProfile.SetHeightCm(body, 200f);
            var comp = SComp<HumanoidProfileComponent>(body);
            Assert.That(comp.Height, Is.EqualTo(200f / proto.AverageHeight).Within(0.0001f));

            // Way out of range: clamped to the max.
            _humanoidProfile.SetHeightCm(body, 99999f);
            comp = SComp<HumanoidProfileComponent>(body);
            Assert.That(comp.Height, Is.EqualTo(proto.MaxHeightScale));

            // Exact conversion for width. (80 cm would be 2.0x and clamp, so use a value inside the range.)
            _humanoidProfile.SetWidthCm(body, proto.AverageWidth * 1.05f);
            comp = SComp<HumanoidProfileComponent>(body);
            Assert.That(comp.Width, Is.EqualTo(1.05f).Within(0.0001f));

            // Way out of range: clamped to the min, and the HeightAdjustedEvent is raised with the final scale.
            listener.Last = null;
            _humanoidProfile.SetWidthCm(body, 1f);
            comp = SComp<HumanoidProfileComponent>(body);

            var scale = _scaleVisuals.GetSpriteScale(body);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(comp.Width, Is.EqualTo(proto.MinWidthScale));
                Assert.That(comp.Height, Is.EqualTo(proto.MaxHeightScale));
                Assert.That(listener.Last, Is.Not.Null);
                Assert.That(scale.X, Is.EqualTo(comp.Width).Within(0.0001f));
                Assert.That(scale.Y, Is.EqualTo(comp.Height).Within(0.0001f));
                Assert.That(listener.Last!.NewScale.X, Is.EqualTo(scale.X).Within(0.0001f));
                Assert.That(listener.Last!.NewScale.Y, Is.EqualTo(scale.Y).Within(0.0001f));
            }
        });
    }

    [Test]
    [TestOf(typeof(HumanoidCharacterProfile)), TestOf(typeof(HumanoidProfileExportV1))]
    [Description("Tests that legacy cm heights migrate to a multiplier on deserialization and in V1 profile exports.")]
    public async Task LegacyHeightMigratesToMultiplier()
    {
        await Server.WaitAssertion(() =>
        {
            var serMan = Server.ResolveDependency<ISerializationManager>();

            // V2 path: ISerializationHooks.AfterDeserialization converts legacy cm (Height > 10) to a multiplier.
            var map = new YamlMappingNode();
            map.Add("height", "165");
            map.Add("width", "1.1");
            var migrated = serMan.Read<HumanoidCharacterProfile>(map.ToDataNode(), notNullableOverride: true);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(migrated.Height, Is.EqualTo(1f).Within(0.0001f));
                Assert.That(migrated.Width, Is.EqualTo(1.1f).Within(0.0001f));
            }

            // Already a multiplier: kept as-is.
            var map2 = new YamlMappingNode();
            map2.Add("height", "1.25");
            map2.Add("width", "1.0");
            var kept = serMan.Read<HumanoidCharacterProfile>(map2.ToDataNode(), notNullableOverride: true);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(kept.Height, Is.EqualTo(1.25f).Within(0.0001f));
                Assert.That(kept.Width, Is.EqualTo(1f).Within(0.0001f));
            }

            // V1 export DTO converts legacy cm itself in ToV2().
            var dto = new HumanoidCharacterProfileV1
            {
                Name = "Test",
                FlavorText = "",
                OocText = "",
                Species = "Human",
                Sex = Sex.Male,
                Age = 30,
                Height = 165f,
                Width = 1.2f,
                Appearance = new HumanoidCharacterAppearanceV1
                {
                    HairStyleId = "",
                    FacialHairStyleId = "",
                },
                MedicalRecord = "",
                SecurityRecord = "",
                EmploymentRecord = "",
                FullName = "",
                DateOfBirth = "",
                Confederation = "",
                BrainSource = "",
                Country = "",
            };

            var v2 = dto.ToV2();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(v2.Height, Is.EqualTo(1f).Within(0.0001f));
                Assert.That(v2.Width, Is.EqualTo(1.2f).Within(0.0001f));
            }
        });
    }
}

/// <summary>
///     Records the last <see cref="HeightAdjustedEvent"/> raised on any <see cref="HumanoidProfileComponent"/>.
/// </summary>
[Reflect(false)]
public sealed partial class HeightAdjustListenerTestSystem : EntitySystem
{
    public HeightAdjustedEvent? Last;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<HumanoidProfileComponent, HeightAdjustedEvent>((_, _, ev) => Last = ev);
    }
}

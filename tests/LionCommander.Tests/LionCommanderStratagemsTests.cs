using Xunit;

public sealed class LionCommanderStratagemsTests
{
    private const string Lion = "unit_spm_primarch_lion";

    [Fact]
    public void DetectsLionAmongChosenCommanders()
    {
        Assert.True(LionCommanderStratagems.IsLionChosen(new[] { "unit_spm_chaplainuniq_default", Lion }, Lion));
    }

    [Fact]
    public void IgnoresSlotsWithoutTheLion()
    {
        Assert.False(LionCommanderStratagems.IsLionChosen(new[] { "unit_spm_chaplainuniq_default" }, Lion));
        Assert.False(LionCommanderStratagems.IsLionChosen(null!, Lion));
        Assert.False(LionCommanderStratagems.IsLionChosen(new[] { Lion }, ""));
    }

    private static readonly HashSet<string> SpaceMarines = new(StringComparer.Ordinal)
    {
        Lion,
        "unit_spm_phoboscptuniq_default",
        "unit_spm_termcptuniq_default",
    };

    [Theory]
    [InlineData("strat_spm_attack_bombingrun", "unit_spm_phoboscptuniq_default")]
    [InlineData("strat_spm_reinforce_terminator", "unit_spm_termcptuniq_default")]
    public void WhitelistsOtherCommanderAbilitiesForTheLion(string stratagem, string hero)
    {
        Assert.True(LionCommanderStratagems.ShouldWhitelist(new[] { Lion }, Lion, stratagem, hero, SpaceMarines));
    }

    [Theory]
    [InlineData("strat_spm_attack_bombingrun", null)]
    [InlineData("strat_spm_attack_bombingrun", Lion)]
    [InlineData("strat_ork_attack_rokdrop", "unit_ork_warbossuniq_default")]
    [InlineData("strat_gm_warlord", "unit_spm_termcptuniq_default")]
    public void LeavesGenericOwnForeignAndGodMachineAbilitiesAlone(string stratagem, string? hero)
    {
        Assert.False(LionCommanderStratagems.ShouldWhitelist(new[] { Lion }, Lion, stratagem, hero!, SpaceMarines));
    }

    [Fact]
    public void WhitelistsNothingWhenTheLionIsNotChosen()
    {
        Assert.False(LionCommanderStratagems.ShouldWhitelist(
            new[] { "unit_spm_phoboscptuniq_default" }, Lion, "strat_spm_reinforce_terminator", "unit_spm_termcptuniq_default", SpaceMarines));
    }

    [Fact]
    public void ExplainsWhyAnAbilityIsNotGranted()
    {
        Assert.Null(LionCommanderStratagems.GetSkipReason(Lion, "strat_spm_reinforce_terminator", "unit_spm_termcptuniq_default", SpaceMarines));
        Assert.Contains("unit_ork_warbossuniq_default", LionCommanderStratagems.GetSkipReason(Lion, "strat_ork_attack_rokdrop", "unit_ork_warbossuniq_default", SpaceMarines));
        Assert.Contains("own", LionCommanderStratagems.GetSkipReason(Lion, "strat_spm_attack_bombingrun", Lion, SpaceMarines));
    }
}

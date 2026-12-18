using DeskBox.Services;
using System.Reflection;

namespace DeskBox.Tests;

public sealed class LocalizationServiceLanguageTests
{
    public static IEnumerable<object[]> RetiredLocales()
    {
        yield return [SettingsService.LanguageChineseTraditional];
        yield return [SettingsService.LanguageHindi];
        yield return [SettingsService.LanguageSpanish];
        yield return [SettingsService.LanguageFrench];
        yield return [SettingsService.LanguageArabic];
        yield return [SettingsService.LanguageBengali];
        yield return [SettingsService.LanguageRussian];
        yield return [SettingsService.LanguageKorean];
        yield return [SettingsService.LanguageTurkish];
        yield return [SettingsService.LanguageEnglish];
        yield return [SettingsService.LanguageJapanese];
    }

    [Fact]
    public void AvailableLanguages_ContainsOnlySimplifiedChinese()
    {
        var localization = TestServices.CreateLocalizationService();

        Assert.Equal(
            [SettingsService.LanguageChinese],
            localization.AvailableLanguageSettings.ToArray());
        Assert.Equal("简体中文", localization.GetLanguageDisplayName(SettingsService.LanguageChinese));
        Assert.True(localization.IsChinese);
        Assert.False(localization.IsEnglish);
    }

    [Theory]
    [MemberData(nameof(RetiredLocales))]
    public void RetiredLocale_ResolvesToSimplifiedChinese(string language)
    {
        var localization = TestServices.CreateLocalizationService(language);

        Assert.Equal(SettingsService.LanguageChinese, localization.CurrentCultureName);
        Assert.Equal("zh", localization.ApiLanguageCode);
        Assert.NotEqual("Onboarding.Step1.Title", localization.T("Onboarding.Step1.Title"));
        Assert.NotEqual("Common.Paste", localization.T("Common.Paste"));
    }

    [Fact]
    public void SimplifiedChineseResourceTable_IsPopulated()
    {
        IReadOnlyDictionary<string, string> table = GetResourceTable("ZhCn");

        Assert.NotEmpty(table);
        Assert.Contains("AppDisplayName", table.Keys);
        Assert.Contains("Onboarding.Step1.Title", table.Keys);
        Assert.Contains("Common.Paste", table.Keys);
    }

    [Theory]
    [MemberData(nameof(RetiredLocales))]
    public void NormalizeLanguageSetting_CollapsesRetiredLocaleToSimplifiedChinese(string language)
    {
        Assert.Equal(SettingsService.LanguageChinese, LocalizationService.NormalizeLanguageSetting(language));
    }

    [Fact]
    public void NormalizeLanguageSetting_CollapsesSystemAndUnknownToSimplifiedChinese()
    {
        Assert.Equal(SettingsService.LanguageChinese, LocalizationService.NormalizeLanguageSetting(null));
        Assert.Equal(SettingsService.LanguageChinese, LocalizationService.NormalizeLanguageSetting(""));
        Assert.Equal(SettingsService.LanguageChinese, LocalizationService.NormalizeLanguageSetting("system"));
        Assert.Equal(SettingsService.LanguageChinese, LocalizationService.NormalizeLanguageSetting("unsupported-locale"));
    }

    [Theory]
    [InlineData("zh-TW", true)]
    [InlineData("zh-HK", true)]
    [InlineData("zh-MO", true)]
    [InlineData("zh-Hant", true)]
    [InlineData("zh_Hant_HK", true)]
    [InlineData("zh-CN", false)]
    [InlineData("zh-SG", false)]
    [InlineData("zh-Hans", false)]
    [InlineData("en-US", false)]
    public void TraditionalChineseCulture_IsRecognized(string cultureName, bool expected)
    {
        Assert.Equal(expected, LocalizationService.IsTraditionalChineseCulture(cultureName));
    }

    [Fact]
    public void InstallLanguageResolver_PrefersPerUserKeyAndFallsBackToMachineDirectInstall()
    {
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            [@"HKEY_LOCAL_MACHINE\Software\DeskBox\DirectInstall"] = SettingsService.LanguageEnglish
        };

        Assert.Equal(
            SettingsService.LanguageEnglish,
            LocalizationService.TryResolveSupportedInstallLanguage((key, _) =>
                values.GetValueOrDefault(key)));

        values[@"HKEY_CURRENT_USER\Software\DeskBox\DirectInstall"] = SettingsService.LanguageJapanese;
        Assert.Equal(
            SettingsService.LanguageJapanese,
            LocalizationService.TryResolveSupportedInstallLanguage((key, _) =>
                values.GetValueOrDefault(key)));

        values[@"HKEY_CURRENT_USER\Software\DeskBox"] = SettingsService.LanguageKorean;
        Assert.Equal(
            SettingsService.LanguageKorean,
            LocalizationService.TryResolveSupportedInstallLanguage((key, _) =>
                values.GetValueOrDefault(key)));

        values[@"HKEY_CURRENT_USER\Software\DeskBox"] = "unsupported-locale";
        Assert.Equal(
            SettingsService.LanguageJapanese,
            LocalizationService.TryResolveSupportedInstallLanguage((key, _) =>
                values.GetValueOrDefault(key)));
    }

    private static IReadOnlyDictionary<string, string> GetResourceTable(string propertyName)
    {
        var property = typeof(LocalizationService).GetProperty(
            propertyName,
            BindingFlags.NonPublic | BindingFlags.Static);

        return Assert.IsAssignableFrom<IReadOnlyDictionary<string, string>>(property?.GetValue(null));
    }
}

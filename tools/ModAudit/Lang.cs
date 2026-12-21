public static class LangProbe
{
    public static void Run(string esp)
    {
        var r = BethesdaTrTranslator.Core.Games.ModTranslationAdvisor.DetectLanguage(new[] { esp }, BethesdaTrTranslator.Core.Models.GameType.SkyrimSE);
        System.Console.WriteLine($"{System.IO.Path.GetFileName(esp)}: dil={r.Language} satır={r.Lines}");
    }
}

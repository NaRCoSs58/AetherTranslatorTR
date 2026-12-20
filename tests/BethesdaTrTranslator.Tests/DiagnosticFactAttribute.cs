using System;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    /// <summary>Kurulu oyun dosyalarını okuyan teşhis testleri: AETHER_DIAG=1 değilse "Atlandı" olarak raporlanır (CI güvenli).</summary>
    public sealed class DiagnosticFactAttribute : FactAttribute
    {
        public DiagnosticFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("AETHER_DIAG") != "1")
                Skip = "Opt-in diagnostic (AETHER_DIAG=1); reads installed game files.";
        }
    }
}

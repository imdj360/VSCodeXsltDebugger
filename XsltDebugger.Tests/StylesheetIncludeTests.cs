using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using FluentAssertions;
using Xunit;
using XsltDebugger.DebugAdapter;

namespace XsltDebugger.Tests;

public sealed class StylesheetIncludeTests : IDisposable
{
    // The space and nested folders check that paths survive conversion to URIs.
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"xslt include-{Guid.NewGuid()}");

    public StylesheetIncludeTests()
    {
        Directory.CreateDirectory(Path.Combine(_dir, "lib", "deep"));
        XsltEngineManager.Reset();
    }

    public void Dispose()
    {
        XsltEngineManager.Reset();
        Directory.Delete(_dir, recursive: true);
    }

    [Theory]
    [InlineData("compiled", "1.0", "include", true)]
    [InlineData("compiled", "1.0", "include", false)]
    [InlineData("compiled", "1.0", "import", true)]
    [InlineData("saxonnet", "1.0", "include", true)]
    [InlineData("saxonnet", "2.0", "include", true)]
    [InlineData("saxonnet", "2.0", "include", false)]
    [InlineData("saxonnet", "2.0", "import", true)]
    public async Task RelativeReferences_ResolveFromTheFileThatContainsThem(string engineType, string version, string element, bool debug)
    {
        Write("lib/deep/inner.xslt", version, "<xsl:template name='inner'>from-inner</xsl:template>");
        Write("lib/shared.xslt", version,
            $"<xsl:{element} href='deep/inner.xslt'/><xsl:template name='shared'><xsl:variable name='v' select=\"'from-shared'\"/><xsl:value-of select='$v'/></xsl:template>");
        var stylesheet = Write("main.xslt", version,
            $"<xsl:{element} href='lib/shared.xslt'/><xsl:template match='/'><xsl:variable name='m' select=\"'from-main'\"/><r><xsl:value-of select='$m'/>|<xsl:call-template name='shared'/>|<xsl:call-template name='inner'/></r></xsl:template>");
        var xml = Path.Combine(_dir, "in.xml");
        File.WriteAllText(xml, "<root/>");

        var log = new List<string>();
        var stops = 0;
        var engine = XsltEngineFactory.CreateEngine(engineType);
        var terminated = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnOutput(string message) { lock (log) log.Add(message); }
        void OnTerminated(int code) => terminated.TrySetResult(code);
        void OnStopped(string file, int line, DebugStopReason reason)
        {
            stops++;
            _ = engine.ContinueAsync();
        }

        XsltEngineManager.SetDebugFlags(debug, LogLevel.Log);
        XsltEngineManager.EngineOutput += OnOutput;
        XsltEngineManager.EngineTerminated += OnTerminated;
        XsltEngineManager.EngineStopped += OnStopped;
        try
        {
            engine.SetBreakpoints(new[] { (stylesheet, 3) });
            await engine.StartAsync(stylesheet, xml, stopOnEntry: false);
            var exitCode = await terminated.Task.WaitAsync(TimeSpan.FromSeconds(20));

            exitCode.Should().Be(0, string.Join("\n", log));
            File.ReadAllText(Path.Combine(_dir, "out", "main.out.xml")).Should().Contain("from-main|from-shared|from-inner");
            (stops > 0).Should().Be(debug);
            if (debug)
            {
                XsltEngineManager.Variables.Should().ContainKey("m");
            }
        }
        finally
        {
            XsltEngineManager.EngineOutput -= OnOutput;
            XsltEngineManager.EngineTerminated -= OnTerminated;
            XsltEngineManager.EngineStopped -= OnStopped;
        }
    }

    private string Write(string name, string version, string content)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path,
            $"<xsl:stylesheet version='{version}' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>\n" +
            content.Replace("<xsl:template match='/'>", "\n<xsl:template match='/'>\n") + "\n</xsl:stylesheet>");
        return path;
    }
}

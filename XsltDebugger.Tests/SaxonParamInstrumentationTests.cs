using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using FluentAssertions;
using Xunit;
using XsltDebugger.DebugAdapter;

namespace XsltDebugger.Tests;

public class SaxonParamInstrumentationTests
{
    [Fact]
    public async Task DebugRun_TemplateWithSeveralParams_CompilesAndCapturesThemAll()
    {
        const string stylesheet = """
            <xsl:stylesheet version="3.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
              <xsl:template match="/">
                <r><xsl:call-template name="address">
                  <xsl:with-param name="street" select="'Main'"/>
                  <xsl:with-param name="city" select="'Ghent'"/>
                </xsl:call-template></r>
              </xsl:template>
              <xsl:template name="address">
                <xsl:param name="street"/>
                <xsl:param name="city"/>
                <xsl:variable name="full" select="concat($street, ', ', $city)"/>
                <xsl:value-of select="$full"/>
              </xsl:template>
            </xsl:stylesheet>
            """;
        var dir = Directory.CreateTempSubdirectory("xslt-params-").FullName;
        var log = new List<string>();
        var terminated = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnOutput(string message) { lock (log) log.Add(message); }
        void OnTerminated(int code) => terminated.TrySetResult(code);

        XsltEngineManager.Reset();
        XsltEngineManager.SetDebugFlags(true, LogLevel.Trace);
        XsltEngineManager.EngineOutput += OnOutput;
        XsltEngineManager.EngineTerminated += OnTerminated;
        try
        {
            var sheet = Path.Combine(dir, "params.xslt");
            var xml = Path.Combine(dir, "in.xml");
            File.WriteAllText(sheet, stylesheet);
            File.WriteAllText(xml, "<root/>");

            await new SaxonEngine().StartAsync(sheet, xml, stopOnEntry: false);

            (await terminated.Task.WaitAsync(TimeSpan.FromSeconds(20))).Should().Be(0, string.Join("\n", log));
            XsltEngineManager.Variables["street"].Should().Be("Main");
            XsltEngineManager.Variables["city"].Should().Be("Ghent");
            XsltEngineManager.Variables["full"].Should().Be("Main, Ghent");
            File.ReadAllText(Path.Combine(dir, "out", "params.out.xml")).Should().Contain("Main, Ghent");
            File.Exists(Path.Combine(dir, "out", "params.instrumented.xslt")).Should().BeTrue();
        }
        finally
        {
            XsltEngineManager.EngineOutput -= OnOutput;
            XsltEngineManager.EngineTerminated -= OnTerminated;
            XsltEngineManager.Reset();
            Directory.Delete(dir, recursive: true);
        }
    }
}

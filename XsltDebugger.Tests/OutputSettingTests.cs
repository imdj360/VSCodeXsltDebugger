using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using FluentAssertions;
using Xunit;
using XsltDebugger.DebugAdapter;

namespace XsltDebugger.Tests;

public sealed class OutputSettingTests : IDisposable
{
    private const string HtmlStylesheet = """
        <xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
          <xsl:output method="html"/>
          <xsl:template match="/"><html><body><br/><p><xsl:value-of select="/root"/></p></body></html></xsl:template>
        </xsl:stylesheet>
        """;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"xslt-output-{Guid.NewGuid()}");
    private readonly string _stylesheet;
    private readonly string _xml;

    public OutputSettingTests()
    {
        Directory.CreateDirectory(_dir);
        _stylesheet = Path.Combine(_dir, "page.xslt");
        _xml = Path.Combine(_dir, "page.xml");
        File.WriteAllText(_stylesheet, HtmlStylesheet);
        File.WriteAllText(_xml, "<root>hello</root>");
        XsltEngineManager.Reset();
    }

    public void Dispose()
    {
        XsltEngineManager.Reset();
        Directory.Delete(_dir, recursive: true);
    }

    private string DefaultOutput => Path.Combine(_dir, "out", "page.out.html");

    [Theory]
    [InlineData("compiled")]
    [InlineData("saxonnet")]
    public async Task Launch_WithOutput_WritesHtmlToThatPathOnly(string engine)
    {
        var output = Path.Combine(_dir, "new", "folder", "page.html");

        var (_, exitCode) = await LaunchAsync(engine, output);

        exitCode.Should().Be(0);
        var html = File.ReadAllText(output);
        html.Should().Contain("<p>hello</p>").And.Contain("<br>");
        File.Exists(DefaultOutput).Should().BeFalse();
    }

    [Theory]
    [InlineData("compiled", null)]
    [InlineData("saxonnet", null)]
    [InlineData("compiled", " ")]
    public async Task Launch_WithoutOutput_KeepsDefaultPath(string engine, string? output)
    {
        var (_, exitCode) = await LaunchAsync(engine, output);

        exitCode.Should().Be(0);
        File.Exists(DefaultOutput).Should().BeTrue();
    }

    [Theory]
    [InlineData("compiled", "1.0", "<xsl:output method='text'/>", ".txt")]
    [InlineData("saxonnet", "2.0", "<xsl:output method='xhtml'/>", ".html")]
    [InlineData("compiled", "1.0", "<xsl:output method='xml'/>", ".xml")]
    [InlineData("compiled", "1.0", "<xsl:output indent='yes'/>", ".xml")]
    [InlineData("compiled", "1.0", "", ".xml")]
    [InlineData("compiled", "1.0", "<xsl:output method='html'/><xsl:output indent='yes'/>", ".html")]
    [InlineData("saxonnet", "2.0", "<xsl:output name='other' method='html'/>", ".xml")]
    [InlineData("compiled", "1.0", "<xsl:include href='shared.xslt'/>", ".html")]
    [InlineData("saxonnet", "2.0", "<xsl:include href='shared.xslt'/>", ".html")]
    public async Task Launch_WithoutOutput_TakesExtensionFromXslOutput(string engine, string version, string declarations, string extension)
    {
        var shared = Path.Combine(_dir, "shared.xslt");
        File.WriteAllText(shared, Stylesheet(version, "<xsl:output method='html'/>"));
        File.WriteAllText(_stylesheet, Stylesheet(version, declarations + "<xsl:template match='/'><r><xsl:value-of select='/root'/></r></xsl:template>"));

        var (_, exitCode) = await LaunchAsync(engine, null);

        exitCode.Should().Be(0);
        Directory.GetFiles(Path.Combine(_dir, "out")).Select(Path.GetFileName).Should().Equal("page.out" + extension);
    }

    [Fact]
    public void Prepare_CircularImport_DoesNotLoopAndOwnMethodWins()
    {
        var other = Path.Combine(_dir, "other.xslt");
        File.WriteAllText(other, Stylesheet("1.0", "<xsl:import href='page.xslt'/><xsl:import href='missing.xslt'/>"));
        File.WriteAllText(_stylesheet, Stylesheet("1.0", "<xsl:import href='other.xslt'/>"));
        TransformOutputPath.Prepare(_stylesheet).Should().EndWith("page.out.xml");

        File.WriteAllText(other, Stylesheet("1.0", "<xsl:output method='html'/>"));
        TransformOutputPath.Prepare(_stylesheet).Should().EndWith("page.out.html");

        File.WriteAllText(_stylesheet, Stylesheet("1.0", "<xsl:import href='other.xslt'/><xsl:output method='text'/>"));
        TransformOutputPath.Prepare(_stylesheet).Should().EndWith("page.out.txt");
    }

    private static string Stylesheet(string version, string content) =>
        $"<xsl:stylesheet version='{version}' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'>{content}</xsl:stylesheet>";

    [Theory]
    [InlineData("page.xslt")]
    [InlineData("page.xml")]
    [InlineData("")]
    public async Task Launch_WithUnsafeOutput_FailsAndLeavesInputsAlone(string name)
    {
        var (response, exitCode) = await LaunchAsync("compiled", Path.Combine(_dir, name));

        exitCode.Should().BeNull();
        response.GetProperty("success").GetBoolean().Should().BeFalse();
        response.GetProperty("message").GetString().Should().Contain("output");
        File.ReadAllText(_stylesheet).Should().Be(HtmlStylesheet);
        File.ReadAllText(_xml).Should().Be("<root>hello</root>");
    }

    [Fact]
    public async Task Cli_LaunchConfigOutput_ResolvesFromWorkspace()
    {
        var writer = new StringWriter();

        var exitCode = await RunCliAsync("result/page.html", writer);

        exitCode.Should().Be(0);
        File.ReadAllText(Path.Combine(_dir, "result", "page.html")).Should().Contain("<p>hello</p>");
        writer.ToString().Should().BeEmpty();
    }

    [Fact]
    public async Task Cli_OutputArgument_OverridesLaunchConfig()
    {
        var cliOutput = Path.Combine(_dir, "cli.html");

        var exitCode = await RunCliAsync("${fileDirname}/config.html", new StringWriter(), "--output", cliOutput);

        exitCode.Should().Be(0);
        File.Exists(cliOutput).Should().BeTrue();
    }

    [Theory]
    [InlineData("${fileDirname}/page.html")]
    [InlineData("page.xml")]
    public async Task Cli_UnusableLaunchConfigOutput_ReturnsExitCode2(string output)
    {
        var exitCode = await RunCliAsync(output, new StringWriter());

        exitCode.Should().Be(2);
        File.ReadAllText(_xml).Should().Be("<root>hello</root>");
    }

    private async Task<int> RunCliAsync(string configOutput, TextWriter writer, params string[] extraArgs)
    {
        var launchJson = Path.Combine(_dir, ".vscode", "launch.json");
        Directory.CreateDirectory(Path.GetDirectoryName(launchJson)!);
        File.WriteAllText(launchJson, JsonSerializer.Serialize(new
        {
            configurations = new[] { new { name = "Html", stylesheet = _stylesheet, xml = _xml, output = configOutput } }
        }));
        var args = new[] { "--transform", "--launch-config", launchJson, "--config-name", "Html" }.Concat(extraArgs).ToArray();
        return await new CliTransformRunner(args, writer).RunAsync();
    }

    private async Task<(JsonElement response, int? exitCode)> LaunchAsync(string engine, string? output)
    {
        var terminated = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnTerminated(int code) => terminated.TrySetResult(code);
        XsltEngineManager.EngineTerminated += OnTerminated;
        try
        {
            using var input = new MemoryStream();
            WriteRequest(input, 1, "launch", new { engine, stylesheet = _stylesheet, xml = _xml, output });
            WriteRequest(input, 2, "configurationDone", new { });
            input.Position = 0;
            using var responses = new MemoryStream();

            await new DapServer(input, responses, new SessionState()).RunAsync();

            var response = ReadMessages(responses.ToArray())
                .Single(m => m.GetProperty("type").GetString() == "response" && m.GetProperty("command").GetString() == "launch");
            int? exitCode = response.GetProperty("success").GetBoolean()
                ? await terminated.Task.WaitAsync(TimeSpan.FromSeconds(20))
                : null;
            return (response, exitCode);
        }
        finally
        {
            XsltEngineManager.EngineTerminated -= OnTerminated;
        }
    }

    private static void WriteRequest(Stream stream, int seq, string command, object arguments)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(new { seq, type = "request", command, arguments });
        stream.Write(Encoding.ASCII.GetBytes($"Content-Length: {body.Length}\r\n\r\n"));
        stream.Write(body);
    }

    private static List<JsonElement> ReadMessages(byte[] data)
    {
        var messages = new List<JsonElement>();
        var position = 0;
        while (position < data.Length)
        {
            var headerLength = data.AsSpan(position).IndexOf("\r\n\r\n"u8);
            var header = Encoding.ASCII.GetString(data, position, headerLength);
            var length = int.Parse(header["Content-Length:".Length..].Trim());
            position += headerLength + 4;
            messages.Add(JsonDocument.Parse(data.AsMemory(position, length)).RootElement.Clone());
            position += length;
        }
        return messages;
    }
}

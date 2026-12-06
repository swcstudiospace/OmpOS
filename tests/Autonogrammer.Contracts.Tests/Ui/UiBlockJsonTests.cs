using System.Text.Json;
using Autonogrammer.Contracts.Serialization;
using Autonogrammer.Contracts.Ui;
using Shouldly;
using Xunit;

namespace Autonogrammer.Contracts.Tests.Ui;

/// <summary>
/// Verifies every <see cref="UiBlock"/> variant round-trips through
/// <see cref="AutonogrammerJsonContext"/> with its documented kind string,
/// and that unknown or missing kinds degrade to <see cref="UnknownBlock"/>.
/// </summary>
public sealed class UiBlockJsonTests
{
    public static TheoryData<string, UiBlock> AllBlocks => new()
    {
        { "markdown", new MarkdownBlock { Id = "b1", Markdown = "# Hello" } },
        { "code", new CodeBlock { Id = "b2", Language = "csharp", Code = "var x = 1;" } },
        { "tool_call", new ToolCallBlock { Id = "b3", CallId = "call-1", ToolName = "bash", Status = "completed", Arguments = JsonDocument.Parse("""{"cmd":"ls"}""").RootElement.Clone() } },
        { "permission", new PermissionBlock { Id = "b4", Prompt = "Allow?", Options = ["Allow", "Deny"] } },
        { "plan", new PlanBlock { Id = "b5", Steps = [new PlanStep { Id = "s1", Text = "Step one" }, new PlanStep { Id = "s2", Text = "Step two", Status = PlanStepStatus.InProgress, Priority = PlanStepPriority.High }] } },
        { "diff", new DiffPlaceholderBlock { Id = "b6", Path = "src/a.cs", Reason = "Too large" } },
        { "tool_result", new ToolResultBlock { Id = "b10", CallId = "call-1", ToolName = "bash", Status = "completed", Output = "a.txt" } },
        { "file_edit", new FileEditBlock { Id = "b11", CallId = "call-2", Path = "src/a.cs", OldText = "old", NewText = "new" } },
        { "image", new ImageBlock { Id = "b12", CallId = "call-3", ToolName = "screenshot", MimeType = "image/png", DataBase64 = "aGVsbG8=", Description = "chart", ByteLength = 5, Omitted = false } },
        { "a2ui-surface", new A2uiSurfaceBlock { Id = "b8", SurfaceId = "s1", Payload = JsonDocument.Parse("""{"catalog":"core"}""").RootElement.Clone() } },
        { "error", new ErrorBlock { Id = "b7", Message = "boom", Retryable = true } },
        { "unknown", new UnknownBlock { Id = "b9", OriginalKind = "unknown", Raw = JsonDocument.Parse("""{"kind":"unknown","id":"b9","note":"kept"}""").RootElement.Clone() } },
    };

    [Theory]
    [MemberData(nameof(AllBlocks))]
    public void EveryBlockKindRoundTripsWithKindFirst(string kind, UiBlock block)
    {
        var json = JsonSerializer.Serialize(block, AutonogrammerJsonContext.Default.UiBlock);

        json.ShouldStartWith($"{{\"kind\":\"{kind}\",");
        var back = JsonSerializer.Deserialize(json, AutonogrammerJsonContext.Default.UiBlock);
        back.ShouldBeOfType(block.GetType());
        JsonSerializer.Serialize(back, AutonogrammerJsonContext.Default.UiBlock).ShouldBe(json);
    }

    [Fact]
    public void MarkdownBlockDeserializesScalarFields()
    {
        const string json = """{"kind":"markdown","id":"b1","markdown":"# Hello"}""";

        var back = JsonSerializer.Deserialize(json, AutonogrammerJsonContext.Default.UiBlock).ShouldBeOfType<MarkdownBlock>();

        back.Id.ShouldBe("b1");
        back.Markdown.ShouldBe("# Hello");
    }

    [Fact]
    public void UnknownKindDeserializesToUnknownBlockAndReserializesByteIdentical()
    {
        const string json = """{"kind":"a2ui","id":"b8","surface":{"x":1},"extra":true}""";

        var back = JsonSerializer.Deserialize(json, AutonogrammerJsonContext.Default.UiBlock).ShouldBeOfType<UnknownBlock>();

        back.OriginalKind.ShouldBe("a2ui");
        JsonSerializer.Serialize(back, AutonogrammerJsonContext.Default.UiBlock).ShouldBe(json);
    }

    [Fact]
    public void MissingKindDeserializesToUnknownBlockWithNullOriginalKind()
    {
        const string json = """{"id":"b9","markdown":"# Hello"}""";

        var back = JsonSerializer.Deserialize(json, AutonogrammerJsonContext.Default.UiBlock).ShouldBeOfType<UnknownBlock>();

        back.OriginalKind.ShouldBeNull();
        back.Id.ShouldBe("b9");
    }

    [Fact]
    public void KnownKindMissingRequiredMemberThrows()
    {
        const string json = """{"kind":"code","id":"b1","language":"csharp"}""";

        Should.Throw<JsonException>(() => JsonSerializer.Deserialize(json, AutonogrammerJsonContext.Default.UiBlock));
    }

    [Theory]
    [InlineData("""[]""")]
    [InlineData("""[{"kind":"markdown"}]""")]
    [InlineData("\"not-an-object\"")]
    [InlineData("""7""")]
    [InlineData("""false""")]
    public void NonObjectRootDegradesToUnknown(string rootJson)
    {
        var back = JsonSerializer.Deserialize(rootJson, AutonogrammerJsonContext.Default.UiBlock);

        var block = back.ShouldBeOfType<UnknownBlock>();
        block.OriginalKind.ShouldBeNull();
        block.Id.ShouldBeEmpty();
        block.Raw.GetRawText().ShouldBe(rootJson);
    }

    [Theory]
    [InlineData("""[1,"two",null]""")]
    [InlineData("\"scalar\"")]
    [InlineData("""42""")]
    [InlineData("""true""")]
    [InlineData("""null""")]
    public void UnknownBlockWritesEveryNonUndefinedRawKindVerbatim(string rawJson)
    {
        using var doc = JsonDocument.Parse(rawJson);
        var block = new UnknownBlock { Id = "b-raw", Raw = doc.RootElement.Clone() };

        JsonSerializer.Serialize<UiBlock>(block, AutonogrammerJsonContext.Default.UiBlock).ShouldBe(rawJson);
    }

    [Theory]
    [InlineData("""[1,"two",null]""")]
    [InlineData("\"scalar\"")]
    [InlineData("""42""")]
    [InlineData("""true""")]
    public void NonObjectRawSurvivesWriteThenReadRoundTrip(string rawJson)
    {
        using var doc = JsonDocument.Parse(rawJson);
        var block = new UnknownBlock { Id = "b-raw", Raw = doc.RootElement.Clone() };
        var written = JsonSerializer.Serialize<UiBlock>(block, AutonogrammerJsonContext.Default.UiBlock);

        var back = JsonSerializer.Deserialize(written, AutonogrammerJsonContext.Default.UiBlock).ShouldBeOfType<UnknownBlock>();
        back.Raw.GetRawText().ShouldBe(rawJson);
    }

    [Fact]
    public void NullTopLevelBlockDeserializesToNullWithoutThrowing()
    {
        // STJ default null handling: the converter is not invoked for a null
        // token; the reference deserializes to null. Must not throw.
        JsonSerializer.Deserialize("null", AutonogrammerJsonContext.Default.UiBlock).ShouldBeNull();
    }
}

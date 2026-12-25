using IoTMate.Contracts;
using IoTMate.Core;
using Xunit;

namespace IoTMate.Core.Tests;

public sealed class IntegrationContractTests
{
    [Fact]
    public void KnowledgeChunking_SameInputProducesSameIdsAndHashes()
    {
        var document = new KnowledgeDocument(
            "manuals/pump.md",
            "text/markdown",
            42,
            "SOURCE",
            "alpha beta gamma delta epsilon zeta eta theta");

        IReadOnlyList<KnowledgeChunk> first = KnowledgeDocumentCatalog.Chunk(document, maxCharacters: 18, overlapCharacters: 4);
        IReadOnlyList<KnowledgeChunk> second = KnowledgeDocumentCatalog.Chunk(document, maxCharacters: 18, overlapCharacters: 4);

        Assert.NotEmpty(first);
        Assert.Equal(first, second);
        Assert.All(first, chunk => Assert.Equal(64, chunk.TextSha256.Length));
    }

    [Fact]
    public async Task KnowledgeCatalog_ReportsPdfAndOfficeDocumentsBeforeIngestion()
    {
        string root = Path.Combine(Path.GetTempPath(), "iotmate-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(root, "notes.md"), "local notes");
            await File.WriteAllBytesAsync(Path.Combine(root, "manual.pdf"), [1, 2, 3]);
            await File.WriteAllBytesAsync(Path.Combine(root, "manual.docx"), [4, 5, 6]);

            var catalog = new KnowledgeDocumentCatalog();
            (IReadOnlyList<KnowledgeDocument> documents, IReadOnlyList<string> unsupported) =
                await catalog.ScanAsync(root);

            Assert.Single(documents);
            Assert.Equal(2, unsupported.Count);
            Assert.Contains("manual.pdf", unsupported);
            Assert.Contains("manual.docx", unsupported);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void IntegrationOptions_DefaultsToTomurLoopbackAndExplicitPaths()
    {
        IoTMateIntegrationOptions options = new();

        Assert.Equal("http://127.0.0.1:5137/", options.TomurBaseAddress.AbsoluteUri);
        Assert.Null(options.CoupletMcpExecutablePath);
        Assert.Null(options.SonnetDbCliPath);
        Assert.Equal("git.exe", options.GitExecutablePath);
    }
}

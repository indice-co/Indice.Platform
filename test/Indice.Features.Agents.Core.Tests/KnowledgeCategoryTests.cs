using System.Security.Claims;
using Indice.Events;
using Indice.Features.Agents.Core.Data;
using Indice.Features.Agents.Core.Events;
using Indice.Features.Agents.Core.Models;
using Indice.Features.Agents.Core.Services;
using Indice.Features.Agents.Core.Workflows.Prompts;
using Indice.Features.Agents.Core.Workflows.Steps;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Indice.Features.Agents.Core.Tests;

public class KnowledgeCategoryTests : IDisposable
{
    private readonly string _databaseName = Guid.NewGuid().ToString();
    private readonly AgentsDbContext _db;
    private readonly AgentsOptions _options = new() { AzureOpenAI = new AgentsOptions.AzureOpenAIOptions { Deployments = new() { Embedding = "test-embedding" } } };
    private readonly StubDescriber _describer = new();
    private readonly StubEmbedder _embedder = new();
    private readonly CategoryCatalogService _catalog;

    public KnowledgeCategoryTests() {
        _db = NewContext();
        _catalog = new CategoryCatalogService(_db, _describer, _embedder, TestDiscoveryCache.Create(_options), Options.Create(_options));
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Another context on the same database, as another request or instance of a farm has.</summary>
    private AgentsDbContext NewContext() => new(new DbContextOptionsBuilder<AgentsDbContext>().UseInMemoryDatabase(_databaseName).Options);

    public void Dispose() => _db.Dispose();

    [Fact]
    public void GetChain_ListsEveryAncestorThenThePath() {
        Assert.Equal(["Acme", "Acme/Faq", "Acme/Faq/Cards"], CategoryPath.GetChain(" Acme / Faq / Cards "));
        Assert.Empty(CategoryPath.GetChain(null));
        Assert.Equal("Acme/Faq", CategoryPath.GetParent("Acme/Faq/Cards"));
        Assert.Null(CategoryPath.GetParent("Acme"));
        Assert.Equal(3, CategoryPath.GetDepth("Acme/Faq/Cards"));
    }

    [Theory]
    [InlineData("Acme/Faq", "Acme", true)]
    [InlineData("acme/faq", "Acme", true)]
    [InlineData("Acme", "Acme", true)]
    [InlineData("AcmeCorp", "Acme", false)]
    [InlineData("Acme", "Acme/Faq", false)]
    public void IsWithin_MatchesThePathAndTheOnesNestedUnderIt(string path, string ancestor, bool expected) {
        Assert.Equal(expected, CategoryPath.IsWithin(path, ancestor));
    }

    [Fact]
    public void NormalizeKeywords_TrimsDropsBlankLongAndDuplicateOnes_AndCaps() {
        var keywords = KnowledgeCategory.NormalizeKeywords([" Cards ", "cards", "", null, new string('x', KnowledgeCategory.KeywordMaxLength + 1), .. Enumerable.Range(1, 20).Select(i => $"k{i}")]);

        Assert.Equal(KnowledgeCategory.MaxKeywords, keywords.Count);
        Assert.Equal("Cards", keywords[0]);
        Assert.Equal("k1", keywords[1]);
    }

    [Theory]
    [InlineData("How do I activate my debit card?", "Debit card", true)]
    [InlineData("Tell me about cardinal numbers", "card", false)]
    [InlineData("I lost my cards", "card", false)]
    [InlineData("Πώς ενεργοποιώ την καρτα μου;", "Κάρτα", true)]
    [InlineData("ΑΝΟΙΓΜΑ ΛΟΓΑΡΙΑΣΜΟΥ", "λογαριασμού", true)]
    [InlineData("ΤΙ ΚΟΣΤΙΖΕΙ Ο ΛΟΓΑΡΙΑΣΜΟΣ", "λογαριασμός", true)]
    [InlineData("What is the IBAN?", "SWIFT", false)]
    public void NamesAnyKeyword_MatchesWholeWordsIgnoringCaseAndAccents(string text, string keyword, bool expected) {
        Assert.Equal(expected, KnowledgeCategory.NamesAnyKeyword(text, [keyword]));
    }

    [Fact]
    public void Replaced_ListsTheNewAndThePreviousCategoryOnce() {
        var id = Guid.NewGuid();

        Assert.Equal(["Acme/Faq", "Acme/Loans"], KnowledgeDocumentsChangedEvent.Replaced(id, " Acme / Faq ", "Acme/Loans").Categories);
        Assert.Equal(["Acme/Faq"], KnowledgeDocumentsChangedEvent.Replaced(id, "Acme/Faq", "acme/faq").Categories);
        Assert.Empty(KnowledgeDocumentsChangedEvent.Replaced(id, null).Categories);
    }

    [Fact]
    public async Task SyncAsync_AddsEveryPathAndAncestor_WithTheirCounts() {
        await AddDocumentAsync("Acme/Faq/Cards", isPrivate: false);
        await AddDocumentAsync("Acme/Faq/Cards", isPrivate: true);
        await AddDocumentAsync("Acme/Loans", isPrivate: true);
        await AddDocumentAsync(null, isPrivate: false);

        var stale = await _catalog.SyncAsync(null, Token);

        var rows = await _db.KnowledgeCategories.OrderBy(row => row.Path).ToListAsync(Token);
        Assert.Equal(["Acme", "Acme/Faq", "Acme/Faq/Cards", "Acme/Loans"], rows.Select(row => row.Path));
        Assert.Equal([3, 2, 2, 1], rows.Select(row => row.DocumentCount));
        Assert.Equal([1, 1, 1, 0], rows.Select(row => row.PublicDocumentCount));
        Assert.Equal([null, "Acme", "Acme/Faq", "Acme"], rows.Select(row => row.ParentPath));
        Assert.Equal([1, 2, 3, 2], rows.Select(row => row.Depth));
        Assert.All(rows, row => Assert.True(row.IsStale));
        Assert.Equal(4, stale.Count);
    }

    [Fact]
    public async Task SyncAsync_RemovesTheCategoriesLeftWithoutDocuments_UnlessLocked() {
        var loans = await AddDocumentAsync("Acme/Loans", isPrivate: false);
        var cards = await AddDocumentAsync("Acme/Cards", isPrivate: false);
        await _catalog.SyncAsync(null, Token);
        var locked = await _db.KnowledgeCategories.SingleAsync(row => row.Path == "Acme/Cards", Token);
        locked.IsLocked = true;
        locked.Description = "Cards.";
        await _db.SaveChangesAsync(Token);

        _db.RemoveRange(loans, cards);
        await _db.SaveChangesAsync(Token);
        await _catalog.SyncAsync(["Acme/Loans", "Acme/Cards"], Token);

        var rows = await _db.KnowledgeCategories.OrderBy(row => row.Path).ToListAsync(Token);
        var kept = Assert.Single(rows);
        Assert.Equal("Acme/Cards", kept.Path);
        Assert.Equal(0, kept.DocumentCount);
    }

    [Fact]
    public async Task SyncAsync_OfADocumentMovedToAnotherCategory_RecountsBothChains() {
        var document = await AddDocumentAsync("Acme/Loans", isPrivate: false);
        await AddDocumentAsync("Acme/Loans", isPrivate: false);
        await _catalog.SyncAsync(null, Token);

        document.Category = "Acme/Cards";
        await _db.SaveChangesAsync(Token);
        await _catalog.SyncAsync(KnowledgeDocumentsChangedEvent.Replaced(document.Id, "Acme/Cards", "Acme/Loans").Categories, Token);

        var counts = await _db.KnowledgeCategories.ToDictionaryAsync(row => row.Path, row => row.DocumentCount, Token);
        Assert.Equal(2, counts["Acme"]);
        Assert.Equal(1, counts["Acme/Loans"]);
        Assert.Equal(1, counts["Acme/Cards"]);
    }

    [Fact]
    public async Task SyncAsync_OfAPrivateCategoryThatGainsAPublicDocument_WithholdsWhatWasGeneratedFromThePrivateOnes() {
        await AddDocumentAsync("Acme/Internal", isPrivate: true);
        await _catalog.SyncAsync(null, Token);
        await _catalog.RefreshAsync(cancellationToken: Token);

        await AddDocumentAsync("Acme/Internal", isPrivate: false);
        var stale = await _catalog.SyncAsync(null, Token);

        var row = await _db.KnowledgeCategories.SingleAsync(row => row.Path == "Acme/Internal", Token);
        Assert.Null(row.Description);
        Assert.Null(row.Keywords);
        Assert.True(row.IsStale);
        Assert.Contains("Acme/Internal", stale);
        Assert.Empty((await _catalog.GetSummariesAsync("Acme", includePrivate: false, Token)).Items);
    }

    [Fact]
    public async Task SyncAsync_OfADocumentIngestedWithoutAnEvent_MarksItsCategoryStaleOnce() {
        var document = await AddDocumentAsync("Acme", isPrivate: false);
        await _catalog.SyncAsync(null, Token);
        await _catalog.RefreshAsync(cancellationToken: Token);
        Assert.Empty(await _catalog.SyncAsync(null, Token));

        // Sampled ten minutes ago; re-ingested with the same counts five minutes later, by a write that published no event.
        var row = await _db.KnowledgeCategories.SingleAsync(Token);
        row.SampledAt = DateTimeOffset.UtcNow.AddMinutes(-10);
        document.IngestedAt = DateTimeOffset.UtcNow.AddMinutes(-5);
        await _db.SaveChangesAsync(Token);
        var stale = await _catalog.SyncAsync(null, Token);
        await _catalog.RefreshAsync(cancellationToken: Token);

        Assert.Equal(["Acme"], stale);
        Assert.Empty(await _catalog.SyncAsync(null, Token));
    }

    [Fact]
    public async Task SyncAsync_OfADocumentIngestedJustBeforeTheSample_ChecksItAgain() {
        var document = await AddDocumentAsync("Acme", isPrivate: false);
        await _catalog.SyncAsync(null, Token);
        await _catalog.RefreshAsync(cancellationToken: Token);

        // Stamped before the sample, committed after it: the sample may not hold it.
        var row = await _db.KnowledgeCategories.SingleAsync(Token);
        document.IngestedAt = row.SampledAt!.Value.AddSeconds(-5);
        await _db.SaveChangesAsync(Token);

        Assert.Equal(["Acme"], await _catalog.SyncAsync(null, Token));
    }

    [Fact]
    public async Task RefreshAsync_OfACategoryChangedWhileItIsGenerated_DiscardsWhatItGenerated_EvenWithTheSameCounts() {
        await AddDocumentAsync("Acme", isPrivate: false);
        await _catalog.SyncAsync(null, Token);
        _describer.OnDescribe = () => {
            // A replacement in another instance, with the same counts, of a category that is already stale.
            using var other = NewContext();
            var catalog = new CategoryCatalogService(other, new StubDescriber(), _embedder, TestDiscoveryCache.Create(_options), Options.Create(_options));
            catalog.SyncAsync(["Acme"], CancellationToken.None).GetAwaiter().GetResult();
        };

        var report = await _catalog.RefreshAsync(cancellationToken: Token);

        Assert.Equal(0, report.Refreshed);
        using var check = NewContext();
        var row = await check.KnowledgeCategories.SingleAsync(Token);
        Assert.True(row.IsStale);
        Assert.Null(row.Description);
    }

    [Fact]
    public async Task SyncAsync_OfACategory_RecountsItsBranchOnly() {
        await AddDocumentAsync("Acme/Faq", isPrivate: false);
        await AddDocumentAsync("Other", isPrivate: false);
        await _catalog.SyncAsync(null, Token);

        await AddDocumentAsync("Other", isPrivate: false);
        var stale = await _catalog.SyncAsync(["Acme/Faq"], Token);

        Assert.Equal(["Acme", "Acme/Faq"], stale);
        Assert.Equal(1, await _db.KnowledgeCategories.Where(row => row.Path == "Other").Select(row => row.DocumentCount).SingleAsync(Token));
    }

    [Fact]
    public async Task RefreshAsync_OfACategoryCuratedWhileItIsGenerated_KeepsTheCuration() {
        await AddDocumentAsync("Acme", isPrivate: false);
        await _catalog.SyncAsync(null, Token);
        _describer.OnDescribe = () => {
            using var other = NewContext();
            var curated = other.KnowledgeCategories.Single(row => row.Path == "Acme");
            curated.Description = "Curated.";
            curated.IsLocked = true;
            curated.UpdatedAt = curated.UpdatedAt.AddSeconds(1);
            other.SaveChanges();
        };

        var report = await _catalog.RefreshAsync(cancellationToken: Token);

        Assert.Equal(0, report.Refreshed);
        Assert.Equal(1, report.Skipped);
        using var check = NewContext();
        var row = await check.KnowledgeCategories.SingleAsync(Token);
        Assert.Equal("Curated.", row.Description);
        Assert.True(row.IsLocked);
    }

    [Fact]
    public async Task RefreshAsync_DescribesAndEmbedsTheStaleCategories_ThenSkipsTheUnchangedOnes() {
        await AddDocumentAsync("Acme/Faq", isPrivate: false, title: "Card activation");
        await _catalog.SyncAsync(null, Token);

        var first = await _catalog.RefreshAsync(cancellationToken: Token);
        await _catalog.SyncAsync(["Acme/Faq"], Token);
        var second = await _catalog.RefreshAsync(["Acme", "Acme/Faq"], cancellationToken: Token);

        Assert.Equal(2, first.Refreshed);
        Assert.Equal(0, second.Refreshed);
        Assert.Equal(2, _describer.Calls);
        var row = await _db.KnowledgeCategories.SingleAsync(row => row.Path == "Acme/Faq", Token);
        Assert.Equal("About Acme/Faq.", row.Description);
        Assert.Equal(["acme"], row.Keywords);
        Assert.NotNull(row.Embedding);
        Assert.Equal("test-embedding", row.EmbeddingModel);
        Assert.False(row.IsStale);
        Assert.Contains("Card activation", _describer.Profiles.Single(profile => profile.Path == "Acme/Faq").Titles);
        Assert.Contains("Faq", _describer.Profiles.Single(profile => profile.Path == "Acme").Subcategories);
    }

    [Fact]
    public async Task RefreshAsync_KeepsTheCuratedDescriptionOfALockedCategory_AndEmbedsIt() {
        await AddDocumentAsync("Acme", isPrivate: false);
        await _catalog.SyncAsync(null, Token);
        var id = await _db.KnowledgeCategories.Select(row => row.Id).SingleAsync(Token);

        await _catalog.UpdateAsync(id, "Curated.", ["Curated keyword"], isLocked: true, Token);
        await _catalog.RefreshAsync(force: true, cancellationToken: Token);

        var row = await _db.KnowledgeCategories.SingleAsync(Token);
        Assert.Equal("Curated.", row.Description);
        Assert.Equal(["Curated keyword"], row.Keywords);
        Assert.NotNull(row.Embedding);
        Assert.Equal(0, _describer.Calls);
    }

    [Fact]
    public async Task GetSummariesAsync_ListsTheDescribedCategoriesWithinTheScope_PublicOnesUnlessAsked() {
        await AddDocumentAsync("Acme/Faq", isPrivate: false);
        await AddDocumentAsync("Acme/Internal", isPrivate: true);
        await AddDocumentAsync("Other", isPrivate: false);
        await _catalog.SyncAsync(null, Token);
        await _catalog.RefreshAsync(cancellationToken: Token);

        var shown = await _catalog.GetSummariesAsync("Acme", includePrivate: false, Token);
        var all = await _catalog.GetSummariesAsync("Acme", includePrivate: true, Token);

        Assert.Equal(["Acme", "Acme/Faq"], shown.Items.Select(item => item.Path));
        Assert.Equal(["Acme", "Acme/Faq", "Acme/Internal"], all.Items.Select(item => item.Path));
    }

    [Fact]
    public async Task Handler_SynchronizesTheCatalog_AndHintsTheStaleCategories() {
        await AddDocumentAsync("Acme/Faq", isPrivate: false);
        var queue = new CategoryRefreshQueue(Options.Create(_options));
        var handler = new CategoryCatalogEventHandler(_catalog, queue, Options.Create(_options), NullLogger<CategoryCatalogEventHandler>.Instance);

        await handler.Handle(KnowledgeDocumentsChangedEvent.Replaced(Guid.NewGuid(), "Acme/Faq"), new PlatformEventArgs());
        await handler.Handle(KnowledgeDocumentsChangedEvent.Replaced(Guid.NewGuid(), "Acme/Faq"), new PlatformEventArgs());

        Assert.Equal(2, await _db.KnowledgeCategories.CountAsync(Token));
        var hinted = new List<string>();
        while (queue.Reader.TryRead(out var path)) {
            hinted.Add(path);
        }
        Assert.Equal(["Acme", "Acme", "Acme/Faq", "Acme/Faq"], hinted.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void SelectCategories_KeepsTheBestWithinTheMargin_PreferringNestedOnes() {
        var options = new AgentsOptions.CategoryRoutingOptions { MaxCategories = 3, MinScore = 0.3, ScoreMargin = 0.05, KeywordBoost = 0.05 };

        var selected = Retriever.SelectCategories([
            Match("Acme", 0.62),
            Match("Acme/Cards", 0.60),
            Match("Acme/Loans", 0.54, namesKeyword: true),
            Match("Acme/Deposits", 0.50),
            Match("Other", 0.58),
        ], options);

        Assert.Equal(["Acme/Cards", "Acme/Loans", "Other"], selected);
    }

    [Fact]
    public void SelectCategories_BelowTheMinimumScore_SelectsNone() {
        var options = new AgentsOptions.CategoryRoutingOptions { MinScore = 0.5 };

        Assert.Empty(Retriever.SelectCategories([Match("Acme", 0.4), Match("Other", 0.3)], options));
    }

    [Fact]
    public void SelectCategories_ANamedKeywordLiftsACategoryIntoTheMargin() {
        var options = new AgentsOptions.CategoryRoutingOptions { MaxCategories = 3, MinScore = 0.3, ScoreMargin = 0.02, KeywordBoost = 0.05 };

        var selected = Retriever.SelectCategories([Match("Acme/Cards", 0.60), Match("Acme/Loans", 0.56, namesKeyword: true)], options);

        Assert.Equal(["Acme/Loans", "Acme/Cards"], selected);
    }

    [Fact]
    public void Interleave_TakesTheListsInTurns_WithoutDuplicates_AndCapsEachDocument() {
        var big = Guid.NewGuid();
        var small = Guid.NewGuid();
        var shared = Chunk(small, 0.7);
        List<IReadOnlyList<RetrievedChunk>> lists = [
            [Chunk(big, 0.9), Chunk(big, 0.89), Chunk(big, 0.88), Chunk(big, 0.87)],
            [shared, Chunk(small, 0.6)],
            [shared],
        ];

        var result = Retriever.Interleave(lists, take: 10, maxPerDocument: 2);

        Assert.Equal([0.9, 0.7, 0.89, 0.6], result.Select(chunk => chunk.Score));
    }

    [Fact]
    public void CapPerDocument_KeepsTheFirstChunksOfEachDocument() {
        var document = Guid.NewGuid();
        var chunks = new[] { Chunk(document, 0.9), Chunk(document, 0.8), Chunk(Guid.NewGuid(), 0.7), Chunk(document, 0.6) };

        Assert.Equal([0.9, 0.8, 0.7], Retriever.CapPerDocument(chunks, 2).Select(chunk => chunk.Score));
        Assert.Equal(4, Retriever.CapPerDocument(chunks, 0).Count());
    }

    [Fact]
    public void Outline_WithCategories_ListsWhatTheyCoverBeforeTheDocuments() {
        var outline = new KnowledgeOutline(
            [new KnowledgeTopic("Cards", "Card activation")],
            HasMore: true,
            Categories: [new KnowledgeCategoryTopic(null, "Retail banking.", []), new KnowledgeCategoryTopic("Cards", "Debit and credit cards.", ["debit card", "κάρτα"])]);

        var prompt = outline.FormatPrompt("How do I activate my card?").ReplaceLineEndings("\n");

        Assert.Equal("""
            KNOWLEDGE BASE OUTLINE:
            CATEGORIES:
            - Retail banking
            - Cards: Debit and credit cards (debit card, κάρτα)
            DOCUMENTS:
            - Cards: Card activation
            - (more documents, not listed)

            QUESTION: How do I activate my card?

            """.ReplaceLineEndings("\n"), prompt);
    }

    [Fact]
    public void DomainsFormat_ShowsThePathRelativeToTheScope() {
        var summary = new KnowledgeCategorySummary("Acme/Faq/Cards", 3, "Debit and credit cards.", ["debit card"], 4);

        Assert.Equal("Acme/Faq/Cards: Debit and credit cards (debit card)", KnowledgeDomainsProvider.Format(summary, null));
        Assert.Equal("Faq/Cards: Debit and credit cards (debit card)", KnowledgeDomainsProvider.Format(summary, "Acme"));
        Assert.Equal("Debit and credit cards (debit card)", KnowledgeDomainsProvider.Format(summary, "Acme/Faq/Cards"));
    }

    [Fact]
    public async Task DomainsProvider_WithMoreCategoriesThanTheBudget_KeepsTheClosestThenTheBroadest() {
        foreach (var path in new[] { "A/X", "A/Y", "B/Z" }) {
            await AddDocumentAsync(path, isPrivate: false);
        }
        await _catalog.SyncAsync(null, Token);
        await _catalog.RefreshAsync(cancellationToken: Token);
        var catalog = new FixedMatchCatalog(_catalog, [new CategoryMatch("B/Z", 3, "About B/Z.", [], 0.9, false)]);
        _options.Discovery.MaxRouterCategories = 3;
        var provider = new KnowledgeDomainsProvider(catalog, _embedder, Options.Create(_options));

        var domains = await provider.GetDomainsAsync(new AgentDomainsContext(null, "Tell me about Z", SignedIn()), Token);

        Assert.Equal(["A: About A (a)", "B: About B (b)", "B/Z: About B/Z (b)"], domains);
    }

    [Fact]
    public async Task DomainsProvider_ListsTheDescribedMatchesThatTheSummariesMiss() {
        foreach (var path in new[] { "A", "B", "C" }) {
            await AddDocumentAsync(path, isPrivate: false);
        }
        await _catalog.SyncAsync(null, Token);
        await _catalog.RefreshAsync(cancellationToken: Token);
        var catalog = new FixedMatchCatalog(_catalog, [
            new CategoryMatch("D/Bare", 2, null, [], 0.9, false),
            new CategoryMatch("C/Unlisted", 2, "Beyond the summaries.", ["unlisted"], 0.8, false),
        ]);
        _options.Discovery.MaxRouterCategories = 2;
        var provider = new KnowledgeDomainsProvider(catalog, _embedder, Options.Create(_options));

        var domains = await provider.GetDomainsAsync(new AgentDomainsContext(null, "Tell me about the unlisted", SignedIn()), Token);

        Assert.Equal(["A: About A (a)", "C/Unlisted: Beyond the summaries (unlisted)"], domains);
    }

    [Fact]
    public async Task DomainsProvider_CoversAMessageThatALowerRankedCategoryNamesByKeyword() {
        var catalog = new FixedMatchCatalog(_catalog, [Match("Acme", 0.2), Match("Acme/Cards", 0.1, namesKeyword: true)]);
        var provider = new KnowledgeDomainsProvider(catalog, _embedder, Options.Create(_options));

        Assert.True(await provider.CoversAsync(new AgentDomainsContext(null, "My card", null), Token));
    }

    [Fact]
    public async Task DomainsProvider_ListsTheCategoriesOfPrivateDocumentsOnly_ToSignedInUsers() {
        await AddDocumentAsync("Acme/Public", isPrivate: false);
        await AddDocumentAsync("Acme/Internal", isPrivate: true);
        await _catalog.SyncAsync(null, Token);
        await _catalog.RefreshAsync(cancellationToken: Token);
        var provider = new KnowledgeDomainsProvider(_catalog, _embedder, Options.Create(_options));

        var guest = await provider.GetDomainsAsync(new AgentDomainsContext("Acme", null, Guest()), Token);
        var anonymous = await provider.GetDomainsAsync(new AgentDomainsContext("Acme", null, null), Token);
        var user = await provider.GetDomainsAsync(new AgentDomainsContext("Acme", null, SignedIn()), Token);

        Assert.DoesNotContain(guest, domain => domain.StartsWith("Internal", StringComparison.Ordinal));
        Assert.Contains(guest, domain => domain.StartsWith("Public", StringComparison.Ordinal));
        Assert.Equal(guest, anonymous);
        Assert.Contains(user, domain => domain.StartsWith("Internal", StringComparison.Ordinal));
    }

    [Fact]
    public void CanReadPrivate_OnlySignedInUsersThatAreNotGuests() {
        Assert.False(KnowledgeAccess.CanReadPrivate(null));
        Assert.False(KnowledgeAccess.CanReadPrivate(new ClaimsPrincipal(new ClaimsIdentity())));
        Assert.False(KnowledgeAccess.CanReadPrivate(Guest()));
        Assert.False(KnowledgeAccess.CanReadPrivate(Principal(new Claim("http://schemas.microsoft.com/identity/claims/identityprovider", "guest"))));
        Assert.False(KnowledgeAccess.CanReadPrivate(Principal(new Claim("amr", "urn:indice:guest"))));
        Assert.False(KnowledgeAccess.CanReadPrivate(Principal(new Claim("http://schemas.microsoft.com/claims/authnmethodsreferences", "urn:indice:guest"))));
        Assert.True(KnowledgeAccess.CanReadPrivate(SignedIn()));
        Assert.True(KnowledgeAccess.CanReadPrivate(Principal(new Claim("idp", "local"))));
    }

    private static ClaimsPrincipal Principal(params Claim[] claims) => new(new ClaimsIdentity([new Claim("sub", "user"), .. claims], authenticationType: "Bearer"));

    private static ClaimsPrincipal SignedIn() => Principal();

    private static ClaimsPrincipal Guest() => Principal(new Claim("idp", KnowledgeAccess.GuestIdentityProvider));

    [Theory]
    [InlineData(0.5, false, true)]
    [InlineData(0.2, true, true)]
    [InlineData(0.2, false, false)]
    public async Task DomainsProvider_CoversAMessageThatACategoryMatches(double similarity, bool namesKeyword, bool expected) {
        var catalog = new FixedMatchCatalog(_catalog, [new CategoryMatch("Acme", 1, "About Acme.", [], similarity, namesKeyword)]);
        var provider = new KnowledgeDomainsProvider(catalog, _embedder, Options.Create(_options));

        Assert.Equal(expected, await provider.CoversAsync(new AgentDomainsContext(null, "Anything", null), Token));
    }

    [Fact]
    public void RouterPrompt_SaysThatTheDomainsOfAnAgentBelongToIt() {
        var renderer = new FileSystemPromptTemplateRenderer(new TestHostEnvironment(Path.Join(Path.GetTempPath(), Guid.NewGuid().ToString("N"))));

        var prompt = renderer.Render(nameof(AgentsConstants.PromptDefaults.IntentRouter), new {
            agents = new object[] {
                new {
                    name = "knowledge",
                    description = "Answers questions grounded in the configured knowledge base.",
                    capabilities = Array.Empty<object>(),
                    domains = new List<string> { "Cards: Debit and credit cards (debit card)", "Loans: Mortgages, consumer loans" },
                    tools = Array.Empty<object>(),
                },
            }
        });
        var systemOne = renderer.Render(nameof(AgentsConstants.PromptDefaults.IntentRouterSystemOne), new { tools = Array.Empty<object>(), domains = true });

        Assert.Contains("Domains: Cards: Debit and credit cards (debit card); Loans: Mortgages, consumer loans.", prompt);
        Assert.Contains("A message about a subject in the domains of an agent belongs to that agent.", prompt);
        Assert.Contains("A message about a subject in the domains of an agent is in scope", systemOne);
    }

    [Fact]
    public void SqlServerModel_MapsTheCatalogTable() {
        using var db = new AgentsDbContext(new DbContextOptionsBuilder<AgentsDbContext>().UseSqlServer("Server=.;Database=x;Trusted_Connection=True;").Options);

        var script = db.Database.GenerateCreateScript();
        var table = script[script.IndexOf("CREATE TABLE [dex].[KnowledgeCategory]", StringComparison.Ordinal)..];
        table = table[..(table.IndexOf(");", StringComparison.Ordinal) + 2)];

        Assert.Contains("[Embedding] vector(1536) NULL", table);
        Assert.Contains("[Keywords] nvarchar(max) NULL", table);
        Assert.Contains("[SampledAt] datetimeoffset NULL", table);
        Assert.Contains("[Path] nvarchar(256) NOT NULL", table);
        Assert.Contains("CREATE UNIQUE INDEX [IX_KnowledgeCategory_Path] ON [dex].[KnowledgeCategory] ([Path]);", script);
    }

    private async Task<DbDocument> AddDocumentAsync(string? category, bool isPrivate, string? title = null) {
        var document = new DbDocument {
            Id = Guid.NewGuid(),
            Title = title ?? $"Document of {category}",
            Source = Guid.NewGuid().ToString("N"),
            Category = category,
            ContentHash = Guid.NewGuid().ToString("N"),
            EmbeddingModel = "test-embedding",
            Status = DocumentStatus.Ingested,
            IsPrivate = isPrivate,
        };
        _db.Add(document);
        await _db.SaveChangesAsync(Token);
        return document;
    }

    private static CategoryMatch Match(string path, double similarity, bool namesKeyword = false) =>
        new(path, CategoryPath.GetDepth(path), null, [], similarity, namesKeyword);

    private static RetrievedChunk Chunk(Guid documentId, double score) =>
        new() { Id = Guid.NewGuid(), Source = new SourceDocumentLink { Id = documentId }, Score = score };

    private sealed class StubDescriber : ICategoryDescriber
    {
        public int Calls { get; private set; }
        public List<CategoryProfile> Profiles { get; } = [];
        public Action? OnDescribe { get; set; }

        public Task<CategoryDescription> DescribeAsync(CategoryProfile profile, CancellationToken cancellationToken = default) {
            Calls++;
            Profiles.Add(profile);
            OnDescribe?.Invoke();
            return Task.FromResult(new CategoryDescription($"About {profile.Path}.", [profile.Path.Split('/')[0].ToLowerInvariant()]));
        }
    }

    private sealed class StubEmbedder : IEmbeddingGenerator<string, Embedding<float>>
    {
        public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(IEnumerable<string> values, EmbeddingGenerationOptions? options = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(new GeneratedEmbeddings<Embedding<float>>(values.Select(_ => new Embedding<float>(Enumerable.Repeat(0.1f, 1536).ToArray()))));

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }

    /// <summary>The catalog, with the matches fixed (the in-memory provider cannot compute vector distances).</summary>
    private sealed class FixedMatchCatalog(ICategoryCatalogService inner, IReadOnlyList<CategoryMatch> matches) : ICategoryCatalogService
    {
        public Task<IReadOnlyList<string>> SyncAsync(IReadOnlyCollection<string>? categories, CancellationToken cancellationToken = default) => inner.SyncAsync(categories, cancellationToken);
        public Task<CategoryRefreshReport> RefreshAsync(IReadOnlyCollection<string>? paths = null, bool force = false, CancellationToken cancellationToken = default) => inner.RefreshAsync(paths, force, cancellationToken);
        public Task<Indice.Types.ResultSet<KnowledgeCategory>> ListAsync(Indice.Types.ListOptions options, string? category = null, CancellationToken cancellationToken = default) => inner.ListAsync(options, category, cancellationToken);
        public Task<KnowledgeCategory?> UpdateAsync(Guid id, string? description, IEnumerable<string>? keywords, bool isLocked, CancellationToken cancellationToken = default) => inner.UpdateAsync(id, description, keywords, isLocked, cancellationToken);
        public Task<KnowledgeCategorySummaries> GetSummariesAsync(string? categoryScope, bool includePrivate, CancellationToken cancellationToken = default) => inner.GetSummariesAsync(categoryScope, includePrivate, cancellationToken);
        public Task<IReadOnlyList<CategoryMatch>> MatchAsync(ReadOnlyMemory<float> queryVector, string? text, string? categoryScope, bool includeScope, bool includePrivate, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CategoryMatch>>(matches.Take(take).ToList());
    }

    private sealed class TestHostEnvironment(string contentRootPath) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = contentRootPath;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}

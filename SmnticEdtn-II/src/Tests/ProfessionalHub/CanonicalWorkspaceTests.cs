using ProfessionalHub.CanonicalWorkspace;
using ProfessionalHub.CanonicalInfrastructure.Yaml;
using ProfessionalHub.Services;
using Xunit;
using Xunit.Abstractions;
using NetArchTest.Rules;
using Microsoft.JSInterop;

namespace ProfessionalHub.Import.Tests;

public class CanonicalWorkspaceTests(ITestOutputHelper output)
{
    private static readonly ICanonicalYamlSerializer Yaml = new YamlDotNetCanonicalSerializer();
    [Fact] public void ParsesDelimitedPasteAndMatchesTemplates() { var svc = new IngestionService(); var parsed = svc.ParseText("Name,Score\nAda,10"); Assert.Equal(2, parsed.Rows.Count); Assert.Equal("Ada", parsed.Rows[1][0]); Assert.Equal("people", svc.MatchTemplates("Ada person", [new("people","People",["person","name"])]).First().TemplateKey); }
    [Fact] public void MediumToleranceRepairsAlignedLedgerSeparatorsWithoutLosingRows() { var parsed=new IngestionService().ParseText("Item                 Amount\nCutlet-annu           -       100\nMum icecream          -        40\nafter lunch snkas& insulation");var normalized=MediumImportNormalizer.Normalize(parsed.Rows.Select(x=>x.ToArray()).ToArray());Assert.Equal(2,normalized.Rows[0].Length);Assert.Equal(2,normalized.Rows[1].Length);Assert.Equal("Cutlet-annu",normalized.Rows[1][0]);Assert.Equal("100",normalized.Rows[1][1]);Assert.Equal(string.Empty,normalized.Rows[^1][1]);Assert.Equal(2,normalized.RemovedSeparatorFields); }
    [Fact] public void TabsTrackDirtyApplyAndClose() { var tabs = new MultiTabBuffer(); var tab = tabs.OpenFromSource("paste","before"); tabs.UpdateText(tab.Id,"after"); Assert.True(tabs.GetTabState(tab.Id)!.Dirty); var saved=""; tabs.ApplyTabToTarget(tab.Id,x=>saved=x); Assert.Equal("after",saved); Assert.False(tabs.GetTabState(tab.Id)!.Dirty); Assert.True(tabs.CloseTab(tab.Id)); }
    [Fact] public void ColumnSelectionAndGroupShiftAreBounded() { var range = new ColumnSelectionRange(4,1,7,2).Normalize(); Assert.Equal(4,range.LineCount); Assert.Equal(5,range.Width); Assert.Equal("    a\n    b",TextEditing.ShiftLines("a\nb",0,1,false)); Assert.Equal("alpha\nbeta\nstay",TextEditing.ShiftLines("\talpha\n    beta\nstay",0,1,true)); }
    [Fact] public void ReorderRemovesSourceTextAndCompacts() { var changed = TextEditing.ReorderAndAlign("aa  one\nbb  two",new(0,1,4,7),[1,0]); Assert.Contains("two",changed); Assert.Contains("one",changed); Assert.Equal(1,changed.Split("one").Length-1); }
    [Fact] public void ZoomOnlyEnablesOverflowWhenNeeded() { var z = new ZoomController(); Assert.Equal("hidden",z.Calculate(50,50,100,100).OverflowX); z.SetZoom(2); Assert.Equal("auto",z.Calculate(60,50,100,100).OverflowX); }
    [Fact] public async Task CanonicalHomeDetectsConflictAndReleasesLease() { var h=new InMemoryCanonicalHome<string,string>(); h.Seed("k","v1"); var lease=await h.CheckoutAsync("k"); h.Seed("k","v2"); var result=await h.ReturnAsync(lease,"v3");Assert.False(result.Success);Assert.True(result.ConflictDetected);Assert.True(lease.IsReleased);var l2=await h.CheckoutAsync("k"); await h.ReleaseWithoutChangesAsync(l2); }
    [Fact] public async Task CanonicalDirectLookupRemainsOneReadAsShelfGrows()
    {
        var storage=new MemoryCanonicalStorage();
        var home=new CanonicalYamlHome<string,CareerDocument>(storage,Yaml,k=>CanonicalRecordPath.Build("Career","Documents",k),x=>x.Key);
        for(var i=0;i<500;i++)
        {
            var record=new CareerDocument($"doc-{i}","Document","Test",$"content-{i}");
            await storage.WriteAsync(CanonicalRecordPath.Build("Career","Documents",record.Key),Yaml.Serialize(record),null);
        }
        storage.ResetCounters();
        const int iterations=1000;
        var timer=System.Diagnostics.Stopwatch.StartNew();
        CareerDocument? located=null;
        for(var i=0;i<iterations;i++)located=await home.LocateAsync("doc-499");
        timer.Stop();
        Assert.NotNull(located);
        Assert.Equal(iterations,storage.ReadCount);
        Assert.Equal(0,storage.ListCount);
        output.WriteLine($"Direct lookup benchmark: {iterations} lookups across 500 shelf records; average {timer.Elapsed.TotalMilliseconds/iterations:F4} ms per lookup (in-memory storage provider).");
    }

    [Fact]
    public async Task StableReminderIdRetryCreatesOneRecordAndCollectionReadReturnsIt()
    {
        var storage = new MemoryCanonicalStorage();
        var session = new SessionYamlStore(new FeatureEnabledJsRuntime());
        var home = new CanonicalShelfHome<StickyReminderSchedule>(
            storage, Yaml, session, "Reminders", "Sticky", "sticky-reminders.yaml", note => note.Id);
        var reminder = new StickyReminderSchedule { Id = "stable-notepad-reminder", Title = "Pay the bill", Body = "Tomorrow" };

        var firstSave = await home.CreateAsync(reminder);
        var retriedSave = await home.CreateAsync(new StickyReminderSchedule
        {
            Id = reminder.Id, Title = reminder.Title, Body = reminder.Body
        });
        var readBack = await home.LocateAsync(reminder.Id);
        var collection = await home.ReadPageAsync(0, 50);

        Assert.True(firstSave.Success);
        Assert.False(retriedSave.Success);
        Assert.True(retriedSave.ConflictDetected);
        Assert.NotNull(readBack);
        Assert.Single(collection.Items);
        Assert.Equal(reminder.Id, collection.Items[0].Id);
        Assert.Equal(readBack.Title, collection.Items[0].Title);
        Assert.Equal(readBack.Body, collection.Items[0].Body);
    }
    [Fact] public async Task PersistentCanonicalHomeUsesOneYamlFilePerEntityAndReturnsWithVersionCheck()
    {
        var storage=new MemoryCanonicalStorage();var home=new CanonicalYamlHome<string,CareerDocument>(storage,Yaml,k=>CanonicalRecordPath.Build("Career","Documents",k),x=>x.Key);
        var initial=new CareerDocument("resume-1","Resume","Resume","before");
        var seeded=await storage.WriteAsync("Career/Documents/resume-1.yaml",Yaml.Serialize(initial),null);
        Assert.True(seeded.Success);
        var lease=await home.CheckoutAsync("resume-1");
        await home.ReturnAsync(lease,lease.WorkingCopy with{Text="after"});
        Assert.True(lease.IsReleased);Assert.Throws<ObjectDisposedException>(()=>_ = lease.WorkingCopy);
        Assert.Equal("after",(await home.LocateAsync("resume-1"))!.Text);
        Assert.Single(await storage.ListAsync("Career/Documents"));
    }
    [Fact] public async Task PersistentCanonicalHomeRejectsExternalVersionChanges()
    {
        var storage=new MemoryCanonicalStorage();var home=new CanonicalYamlHome<string,CareerDocument>(storage,Yaml,k=>CanonicalRecordPath.Build("Career","Documents",k),x=>x.Key);
        await storage.WriteAsync("Career/Documents/doc-1.yaml",Yaml.Serialize(new CareerDocument("doc-1","Doc","Doc","v1")),null);
        var lease=await home.CheckoutAsync("doc-1");
        await storage.WriteAsync("Career/Documents/doc-1.yaml",Yaml.Serialize(new CareerDocument("doc-1","Doc","Doc","outside")),lease.Version);
        var result=await home.ReturnAsync(lease,lease.WorkingCopy with{Text="mine"});Assert.False(result.Success);Assert.True(result.ConflictDetected);
        Assert.True(lease.IsReleased);Assert.Equal("outside",(await home.LocateAsync("doc-1"))!.Text);
    }
    [Fact] public void ExceptionEngineEvaluatesRuleFamilies() { var rows=new ExceptionEngine().Evaluate([new("GLE0001","threshold","sku-1","stock",3,">",2),new("SCE0001","stock","sku-2","onhand",0,"=",0),new("CE0001","comparison","sku-3","sales",5,">",4)]); Assert.Equal(3,rows.Count); Assert.Equal(3,rows.Select(x=>x.Family).Distinct().Count()); }
    [Fact] public void CanonicalPathsAreDeterministicAndRejectTraversal() { Assert.Equal("Career/Documents/record-1.yaml",CanonicalRecordPath.Build("Career","Documents","record-1")); Assert.Equal("Vault/ReminderState/record%3Aexpiry%3A2026-12-06.yaml",CanonicalRecordPath.Build("Vault","ReminderState","record:expiry:2026-12-06")); Assert.Equal("Vault/Entries/record%21%27%28%29%2A.yaml",CanonicalRecordPath.Build("Vault","Entries","record!'()*")); Assert.Throws<ArgumentException>(()=>CanonicalRecordPath.Build("Career","..","record")); }
    [Fact] public void ExceptionQueriesCoverStockActivityRankingAndComparison() { var engine=new ExceptionEngine();var data=new[]{new MetricObservation("a","product","sales",100,Stock:8,Orders:4,Activity:2,ContributionPercent:40,ForwardCover:2,Rank:1,PreviousRank:4),new MetricObservation("b","product","sales",10,Stock:0,Orders:0,Activity:0,ContributionPercent:5,ForwardCover:0,Rank:5,PreviousRank:2)};Assert.Contains(engine.EvaluateObservations(data,new("Zero/Stock/Availability & Activity","sales","=",0)),x=>x.Code=="SCE0001");Assert.Contains(engine.EvaluateObservations(data,new("Greater/Lesser & Threshold","sales","rise",2)),x=>x.Code=="GLE0005");Assert.Contains(engine.EvaluateObservations(data,new("Comparison & Top/Bottom Ranking","sales",">",0,ComparisonMode:"Average")),x=>x.EntityKey=="a");Assert.Single(engine.EvaluateObservations(data,new("Comparison & Top/Bottom Ranking","sales",">",0,RankingMode:"Top",TopBottomCount:1))); }
    [Fact] public void LookbackFiltersPeriodsAndAlertRulesApplySeverityAndFamily() { var engine=new ExceptionEngine();var data=new[]{new MetricObservation("recent","product","stock",5,PeriodsAgo:0),new MetricObservation("old","product","stock",9,PeriodsAgo:3)};var matches=engine.EvaluateObservations(data,new("Greater/Lesser & Threshold","stock",">",1,LookbackPeriods:2));Assert.Single(matches);Assert.Equal("recent",matches[0].EntityKey);var records=new[]{new ExceptionRecord("x","Greater/Lesser & Threshold","k","m",ExceptionSeverity.Warning),new ExceptionRecord("y","Other","k2","m",ExceptionSeverity.Info)};var alerts=engine.MatchAlerts(records,[new("low","Greater/Lesser & Threshold",nameof(ExceptionSeverity.Warning)),new("off","",nameof(ExceptionSeverity.Info),false)]);Assert.Single(alerts); }
    [Fact] public void ReportFiltersGroupsAndExports() { var engine=new ExceptionEngine();var rows=new[]{new ExceptionRecord("a","stock","k1","m",ExceptionSeverity.Error),new ExceptionRecord("b","stock","k2","m",ExceptionSeverity.Warning),new ExceptionRecord("c","mapping","k3","m",ExceptionSeverity.Error)};var report=engine.BuildReport(rows,new("stock",Severity:"Error",GroupBy:"Family"));Assert.Single(report.Items);Assert.Equal(1,report.Groups["stock"]);Assert.Contains("Code,Family",engine.Export(report.Items,"csv").Content);Assert.Equal("application/json",engine.Export(report.Items,"json").ContentType); }
    [Fact] public async Task ReleasedLeaseCannotBeReturnedAndCopiesAreIsolated() { var home=new InMemoryCanonicalHome<string,Dictionary<string,string>>();home.Seed("x",new(){["name"]="before"});var lease=await home.CheckoutAsync("x");lease.WorkingCopy["name"]="edited";var fresh=await home.CheckoutAsync("x");Assert.Equal("before",fresh.WorkingCopy["name"]);await home.ReleaseWithoutChangesAsync(lease);Assert.Throws<ObjectDisposedException>(()=>_ = lease.WorkingCopy);await Assert.ThrowsAsync<InvalidOperationException>(()=>home.ReturnAsync(lease,new Dictionary<string,string>()).AsTask()); }

    private sealed class StubExtractor(string extension) : IFileContentExtractor { public string Extension=>extension; public ValueTask<FileExtraction> ExtractAsync(string fileName,ReadOnlyMemory<byte> bytes,CancellationToken cancellationToken=default)=>ValueTask.FromResult(new FileExtraction(fileName,extension,"text",[])); }
    [Fact] public async Task FileRouterRejectsUnknownAndRoutesKnownFormats() { var router=new MultiFormatIngestionRouter([new StubExtractor(".txt"),new StubExtractor(".pdf")]);Assert.Equal("text",(await router.ExtractAsync("sample.txt",new byte[]{1})).Text);await Assert.ThrowsAsync<NotSupportedException>(()=>router.ExtractAsync("sample.docx",new byte[]{1}).AsTask());await Assert.ThrowsAsync<InvalidDataException>(()=>router.ExtractAsync("sample.txt",ReadOnlyMemory<byte>.Empty).AsTask()); }
    [Fact] public void CoreAssemblyHasNoBlazorYamlOrWebUiReferences() { var refs=typeof(ICanonicalHome<,>).Assembly.GetReferencedAssemblies().Select(x=>x.Name??"");Assert.DoesNotContain(refs,x=>x.StartsWith("Microsoft.AspNetCore",StringComparison.Ordinal));Assert.DoesNotContain(refs,x=>x.Equals("Microsoft.JSInterop",StringComparison.Ordinal));Assert.DoesNotContain(refs,x=>x.Contains("Radzen",StringComparison.OrdinalIgnoreCase));Assert.DoesNotContain(refs,x=>x.Contains("YamlDotNet",StringComparison.OrdinalIgnoreCase)); }

    [Fact] public void CanonicalCorePassesNetArchTestDependencyBoundaries()
    {
        var assembly=typeof(ICanonicalHome<,>).Assembly;
        var noAspNet=Types.InAssembly(assembly).That().AreClasses().ShouldNot().HaveDependencyOn("Microsoft.AspNetCore").GetResult();
        var noJsInterop=Types.InAssembly(assembly).That().AreClasses().ShouldNot().HaveDependencyOn("Microsoft.JSInterop").GetResult();
        var noYaml=Types.InAssembly(assembly).That().AreClasses().ShouldNot().HaveDependencyOn("YamlDotNet").GetResult();
        var noRadzen=Types.InAssembly(assembly).That().AreClasses().ShouldNot().HaveDependencyOn("Radzen").GetResult();
        Assert.True(noAspNet.IsSuccessful);
        Assert.True(noJsInterop.IsSuccessful);
        Assert.True(noYaml.IsSuccessful);
        Assert.True(noRadzen.IsSuccessful);
    }

    [Fact] public void CanonicalCoreDoesNotDependOnWebPersistenceOrBrowserAdapters()
    {
        var references=typeof(ICanonicalHome<,>).Assembly.GetReferencedAssemblies().Select(x=>x.Name??"").ToArray();
        Assert.DoesNotContain(references,x=>x.Contains("Http",StringComparison.OrdinalIgnoreCase)&&x.Contains("AspNet",StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(references,x=>x.Contains("WebApp",StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(references,x=>x.Contains("Browser",StringComparison.OrdinalIgnoreCase));
        Assert.Contains(typeof(ICanonicalStorageProvider).Assembly.GetTypes(),x=>x==typeof(ICanonicalHome<,>));
    }

    [Fact] public void YamlInfrastructureDependsOnCanonicalCoreWithoutReferencingTheWebHost()
    {
        var references=typeof(YamlDotNetCanonicalSerializer).Assembly.GetReferencedAssemblies().Select(x=>x.Name??"").ToArray();
        Assert.Contains(references,x=>x.Contains("CanonicalWorkspace",StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(references,x=>x.StartsWith("Microsoft.AspNetCore",StringComparison.Ordinal));
        Assert.DoesNotContain(references,x=>x.Contains("ProfessionalHub",StringComparison.OrdinalIgnoreCase)&&!x.Contains("CanonicalWorkspace",StringComparison.OrdinalIgnoreCase));
    }
    [Fact] public void YamlSerializerLivesInTheInfrastructureAssembly() { var assembly=typeof(YamlDotNetCanonicalSerializer).Assembly;Assert.Contains(assembly.GetReferencedAssemblies(),x=>x.Name?.Contains("YamlDotNet",StringComparison.OrdinalIgnoreCase)==true);Assert.DoesNotContain(typeof(ICanonicalHome<,>).Assembly.GetReferencedAssemblies(),x=>x.Name?.Contains("YamlDotNet",StringComparison.OrdinalIgnoreCase)==true); }
    [Fact] public void EveryRazorComponentInjectingCanonicalHomeUsesTheLeaseDisposalBase()
    {
        var assembly=typeof(CareerDocumentHome).Assembly;
        var consumers=assembly.GetTypes().Where(type=>type.GetProperties(System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic)
            .Any(property=>property.GetCustomAttributes(typeof(Microsoft.AspNetCore.Components.InjectAttribute),true).Length>0
                && property.PropertyType.IsGenericType
                && property.PropertyType.GetGenericTypeDefinition()==typeof(ICanonicalHome<,>))).ToArray();
        Assert.NotEmpty(consumers);
        foreach(var component in consumers)
            Assert.True(typeof(ProfessionalHub.Services.CanonicalComponentBase).IsAssignableFrom(component),$"{component.FullName} must inherit CanonicalComponentBase.");
    }

    [Fact] public async Task ComponentBorrowHelperReturnsOrReleasesTheLease()
    {
        var home=new InMemoryCanonicalHome<string,string>();
        home.Seed("k","before");
        var component=new BorrowingLeaseComponent();
        var lease=await component.BorrowAsyncForTest(home,"k");
        var returned=await component.ReturnAsyncForTest(home,lease,"after");
        Assert.True(returned.Success);
        Assert.True(lease.IsReleased);
        component.Dispose();

        var secondComponent=new BorrowingLeaseComponent();
        var outstanding=await secondComponent.BorrowAsyncForTest(home,"k");
        secondComponent.Dispose();
        Assert.True(outstanding.IsReleased);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>home.ReturnAsync(outstanding,"ignored").AsTask());
    }
    [Fact] public async Task CanonicalCollectionLoadDoesNotCopyOrImportOtherData()
    {
        var unusedSourceJson=System.Text.Json.JsonSerializer.Serialize(new List<QuickCaptureItem>
        {
            new(){Id="capture-1",KeyName="Reference",KeyValue="not copied"}
        });
        var runtime=new TestYamlRuntime(unusedSourceJson);
        var storage=new MemoryCanonicalStorage();
        var store=new CanonicalCollectionStore(new SessionYamlStore(runtime),storage,Yaml);

        var snapshot=await store.LoadAsync<QuickCaptureItem>("quick-capture.yaml","Notes","Captures",x=>x.Id);

        Assert.Empty(snapshot.Items);
        Assert.Empty(await storage.ListAsync("Notes/Captures/"));
        Assert.Equal(0,storage.WriteCount);
    }

    [Fact] public async Task CanonicalCollectionLocateAndCheckoutUseOnlyTheRequestedCanonicalKey()
    {
        var storage=new MemoryCanonicalStorage();
        var item=new QuickCaptureItem{Id="capture-target",KeyName="Reference",KeyValue="original"};
        var document=new CanonicalCollectionDocument<QuickCaptureItem>
        {
            Canonical=new CanonicalCollectionMetadata{ModuleName="Notes",EntityFolder="Captures",EntityId=item.Id,LastModifiedUtc=DateTimeOffset.UtcNow.ToString("O")},
            Record=item
        };
        await storage.WriteAsync("Notes/Captures/capture-target.yaml",Yaml.Serialize(document),null);
        var store=new CanonicalCollectionStore(new SessionYamlStore(new TestYamlRuntime("[]")),storage,Yaml);

        var located=await store.LocateAsync<QuickCaptureItem>("Notes","Captures","capture-target");
        Assert.Equal("original",located!.KeyValue);
        Assert.Equal(1,storage.ReadCount);
        Assert.Equal(0,storage.ListCount);

        var lease=await store.CheckoutAsync<QuickCaptureItem>("Notes","Captures","capture-target","QuickCapture");
        lease.WorkingCopy.KeyValue="returned";
        var returned=await store.ReturnAsync("Notes","Captures",lease,lease.WorkingCopy,x=>x.Id);
        Assert.True(returned.Success);
        Assert.True(lease.IsReleased);
        Assert.Equal(0,store.ActiveLeaseCount);
        Assert.Equal("returned",(await store.LocateAsync<QuickCaptureItem>("Notes","Captures","capture-target"))!.KeyValue);
        Assert.Equal(0,storage.ListCount);
    }

    [Fact] public async Task CanonicalShelfPageRejectsDuplicateEntityIds()
    {
        var storage = new MemoryCanonicalStorage();
        var duplicate = new ShelfTestEntity("same-id", "Notes", "Captures", DateTimeOffset.UtcNow);
        foreach (var file in new[] { "capture-a.yaml", "capture-b.yaml" })
        {
            var document = new CanonicalCollectionDocument<ShelfTestEntity>
            {
                Canonical = new CanonicalCollectionMetadata
                {
                    ModuleName = "Notes", EntityFolder = "Captures", EntityId = duplicate.Id,
                    LastModifiedUtc = DateTimeOffset.UtcNow.ToString("O")
                },
                Record = duplicate
            };
            await storage.WriteAsync($"Notes/Captures/{file}", Yaml.Serialize(document), null);
        }

        var home = new CanonicalShelfHome<ShelfTestEntity>(
            storage, Yaml, new SessionYamlStore(new TestYamlRuntime("[]")),
            "Notes", "Captures", "quick-capture.yaml", item => item.Id);

        await Assert.ThrowsAsync<InvalidDataException>(() => home.ReadPageAsync().AsTask());
    }

    [Fact] public async Task CanonicalPageLoadReturnsOnlyRequestedRecordsAndTheirVersions()
    {
        var storage=new MemoryCanonicalStorage();
        for(var i=1;i<=3;i++)
        {
            var item=new QuickCaptureItem{Id=$"capture-{i}",KeyName="Reference",KeyValue=$"value-{i}"};
            var document=new CanonicalCollectionDocument<QuickCaptureItem>
            {
                Canonical=new CanonicalCollectionMetadata{ModuleName="Notes",EntityFolder="Captures",EntityId=item.Id,LastModifiedUtc=DateTimeOffset.UtcNow.ToString("O")},
                Record=item
            };
            await storage.WriteAsync($"Notes/Captures/{item.Id}.yaml",Yaml.Serialize(document),null);
        }
        storage.ResetCounters();
        var store=new CanonicalCollectionStore(new SessionYamlStore(new TestYamlRuntime("[]")),storage,Yaml);

        var page=await store.LoadPageAsync<QuickCaptureItem>("quick-capture.yaml","Notes","Captures",x=>x.Id,offset:1,pageSize:1);

        Assert.Single(page.Items);
        Assert.Equal("capture-2",page.Items[0].Id);
        Assert.Equal(3,page.Total);
        Assert.True(page.HasMore);
        Assert.NotNull(page.Versions["capture-2"]);
        Assert.Equal(0,storage.ListCount);
        Assert.Equal(0,storage.ReadCount);
    }

    [Theory]
    [InlineData("OCR upload","image processing failed","Ingestion")]
    [InlineData("Read YAML","parse error","Parsing")]
    [InlineData("Import row","required field is missing","Validation")]
    [InlineData("Save document","lease expired","Lease lifecycle")]
    [InlineData("Connect storage","Google Drive permission denied","Provider")]
    [InlineData("Save record","version conflict","Conflict")]
    [InlineData("Save record","persistence save failed","Persistence")]
    [InlineData("Open folder","storage quota exceeded","Storage")]
    [InlineData("Background job","unexpected failure","Task / Processing")]
    public void TaskFailureClassificationUsesRecordedFailureText(string title,string message,string expectedFamily)
    {
        Assert.Equal(expectedFamily,ExceptionEngine.ClassifyTaskFailure(title,message));
    }

    [Fact] public void ExceptionReportsFilterGroupAndSortResults()
    {
        var engine=new ExceptionEngine();
        var source=new[]
        {
            new ExceptionRecord("E001","Storage","record-a","Storage failure",ExceptionSeverity.Error,1,0),
            new ExceptionRecord("W001","Storage","record-b","Storage warning",ExceptionSeverity.Warning,1,0),
            new ExceptionRecord("E002","Validation","record-c","Validation failure",ExceptionSeverity.Error,1,0)
        };
        var report=engine.BuildReport(source,new ExceptionReportOptions(Severity:"Error",GroupBy:"Family",SortBy:"Entity",Descending:false));
        Assert.Equal(2,report.Items.Count);
        Assert.Equal("record-a",report.Items[0].EntityKey);
        Assert.Equal(2,report.SeverityCounts["Error"]);
        Assert.Equal(1,report.Groups["Storage"]);
        Assert.Equal(1,report.Groups["Validation"]);
    }

    [Fact] public void ExceptionRiseAndFallUsePreviousMetricValues()
    {
        var engine=new ExceptionEngine();
        var source=new[]
        {
            new MetricObservation("merchant-a","Retail","Amount",18,Previous:10),
            new MetricObservation("merchant-b","Retail","Amount",4,Previous:10)
        };
        var rises=engine.EvaluateObservations(source,new ExceptionQuery("Finance","Amount","rise",5));
        var falls=engine.EvaluateObservations(source,new ExceptionQuery("Finance","Amount","fall",5));
        Assert.Single(rises);
        Assert.Equal("merchant-a",rises[0].EntityKey);
        Assert.Equal(8,rises[0].Actual);
        Assert.Single(falls);
        Assert.Equal("merchant-b",falls[0].EntityKey);
        Assert.Equal(6,falls[0].Actual);
    }

    [Fact] public void ExceptionRiseAndFallSupportPercentageThresholds()
    {
        var engine=new ExceptionEngine();
        var source=new[]
        {
            new MetricObservation("rise-20","Retail","Amount",120,Previous:100),
            new MetricObservation("rise-10","Retail","Amount",110,Previous:100),
            new MetricObservation("fall-20","Retail","Amount",80,Previous:100),
            new MetricObservation("fall-10","Retail","Amount",90,Previous:100)
        };
        var rises=engine.EvaluateObservations(source,new ExceptionQuery("Finance","Amount","rise",15,ThresholdIsPercent:true));
        var falls=engine.EvaluateObservations(source,new ExceptionQuery("Finance","Amount","fall",15,ThresholdIsPercent:true));
        Assert.Single(rises);
        Assert.Equal("rise-20",rises[0].EntityKey);
        Assert.Equal(20,rises[0].Actual);
        Assert.Equal(15,rises[0].Threshold);
        Assert.Single(falls);
        Assert.Equal("fall-20",falls[0].EntityKey);
        Assert.Equal(20,falls[0].Actual);
        Assert.Equal(15,falls[0].Threshold);
    }

    [Fact] public void ExceptionRiseAndFallPreserveRankComparison()
    {
        var engine=new ExceptionEngine();
        var source=new[]
        {
            new MetricObservation("rank-up","Retail","Amount",100,Rank:2,PreviousRank:5),
            new MetricObservation("rank-down","Retail","Amount",100,Rank:7,PreviousRank:4)
        };
        var rises=engine.EvaluateObservations(source,new ExceptionQuery("Finance","Amount","rise",2));
        var falls=engine.EvaluateObservations(source,new ExceptionQuery("Finance","Amount","fall",2));
        Assert.Single(rises);
        Assert.Equal("rank-up",rises[0].EntityKey);
        Assert.Equal(3,rises[0].Actual);
        Assert.Single(falls);
        Assert.Equal("rank-down",falls[0].EntityKey);
        Assert.Equal(3,falls[0].Actual);
    }

    [Fact] public void ExceptionAlertsRespectFamilyAndMinimumSeverity()
    {
        var engine=new ExceptionEngine();
        var source=new[]
        {
            new ExceptionRecord("I001","Task / Processing","task-info","Info",ExceptionSeverity.Info,1,0),
            new ExceptionRecord("E001","Task / Processing","task-error","Failure",ExceptionSeverity.Error,1,0),
            new ExceptionRecord("E002","Storage","storage-error","Failure",ExceptionSeverity.Error,1,0)
        };
        var alerts=engine.MatchAlerts(source,[new ExceptionAlertRule("Task failures","Task / Processing","Warning")]);
        Assert.Single(alerts);
        Assert.Equal("task-error",alerts[0].EntityKey);
    }

    [Fact] public void CanonicalCollectionEnvelopeRoundTripsExistingFeatureRecords()
    {
        var item=new QuickCaptureItem { Id="capture-1",Date=new DateOnly(2026,12,6),KeyName="Reference",KeyValue="value",CapturedUtc=DateTimeOffset.UtcNow };
        var original=new CanonicalCollectionDocument<QuickCaptureItem>
        {
            Canonical=new CanonicalCollectionMetadata{ModuleName="Notes",EntityFolder="Captures",EntityId=item.Id,LastModifiedUtc=DateTimeOffset.UtcNow.ToString("O")},
            Record=item
        };
        var yaml=Yaml.Serialize(original);
        var restored=Yaml.Deserialize<CanonicalCollectionDocument<QuickCaptureItem>>(yaml);
        Assert.NotNull(restored);
        Assert.Equal(item.Id,restored!.Canonical.EntityId);
        Assert.Equal(item.KeyValue,restored.Record.KeyValue);
        Assert.Equal(item.CapturedUtc,restored.Record.CapturedUtc);
        Assert.Equal(item.Date,restored.Record.Date);
    }
    [Fact] public void YamlCodecRoundTripsCanonicalEntities() { var original=new CareerDocument("career/01","Resume","Resume","Example text");var yaml=Yaml.Serialize(original);var restored=Yaml.Deserialize<CareerDocument>(yaml);Assert.Equal(original.LastModifiedUtc,restored!.LastModifiedUtc);Assert.Equal(original,restored); }
    [Fact] public async Task CanonicalComponentDisposalReleasesItsLease() { var home=new InMemoryCanonicalHome<string,string>();home.Seed("k","before");var lease=await home.CheckoutAsync("k");var component=new LeaseComponent();component.Hold(()=>home.ReleaseWithoutChangesAsync(lease));component.Dispose();await Assert.ThrowsAsync<InvalidOperationException>(()=>home.ReturnAsync(lease,"after").AsTask()); }

    [Fact] public async Task CanonicalComponentReleasesOutstandingLeasesInReverseOrderAndSkipsReturnedLeases()
    {
        var released=new List<int>();var component=new LeaseComponent();
        component.Hold(()=>{released.Add(1);return ValueTask.CompletedTask;});
        var returned=component.Hold(()=>{released.Add(2);return ValueTask.CompletedTask;});
        component.MarkReturned(returned);
        component.Hold(()=>{released.Add(3);return ValueTask.CompletedTask;});
        component.Dispose();
        component.Dispose();
        Assert.Equal(new[]{3,1},released);
    }

    private sealed class LeaseComponent : ProfessionalHub.Services.CanonicalComponentBase
    {
        public Guid Hold(Func<ValueTask> release)=>TrackLease(release);
        public void MarkReturned(Guid id)=>ForgetLease(id);
    }

    private sealed class BorrowingLeaseComponent : ProfessionalHub.Services.CanonicalComponentBase
    {
        public Task<CheckoutLease<string,string>> BorrowAsyncForTest(ICanonicalHome<string,string> home,string id)
            => BorrowAsync(home,id,"test component");
        public ValueTask<ReturnResult> ReturnAsyncForTest(ICanonicalHome<string,string> home,CheckoutLease<string,string> lease,string updated)
            => ReturnBorrowedAsync(home,lease,updated);
    }
    private sealed class TestYamlRuntime(string json) : IJSRuntime
    {
        private static TValue Result<TValue>(string identifier, string json) =>
            identifier == "professionalHub.sessionFolder.isFeatureEnabled" ? (TValue)(object)true : (TValue)(object)json;
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            ValueTask.FromResult(Result<TValue>(identifier, json));
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            ValueTask.FromResult(Result<TValue>(identifier, json));
    }
    public sealed class ShelfTestEntity : ICanonicalEntity<string>
    {
        public ShelfTestEntity() { }
        public ShelfTestEntity(string id, string moduleName, string entityFolder, DateTimeOffset lastModifiedUtc)
        {
            Id = id;
            ModuleName = moduleName;
            EntityFolder = entityFolder;
            LastModifiedUtc = lastModifiedUtc;
        }

        public string Id { get; init; } = string.Empty;
        public string ModuleName { get; init; } = string.Empty;
        public string EntityFolder { get; init; } = string.Empty;
        public DateTimeOffset LastModifiedUtc { get; init; }
        public string? VersionToken { get; init; }
    }
    private sealed class FeatureEnabledJsRuntime : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
            => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            if (identifier != "professionalHub.sessionFolder.isFeatureEnabled" || typeof(TValue) != typeof(bool))
                throw new NotSupportedException($"Unexpected JavaScript call: {identifier}");
            return ValueTask.FromResult((TValue)(object)true);
        }
    }
    private sealed class MemoryCanonicalStorage : ICanonicalPagedStorageProvider
    {
        private readonly Dictionary<string,(string Yaml,string Version)> files=[];
        public int WriteCount { get; private set; }
        public int ReadCount { get; private set; }
        public int ListCount { get; private set; }
        public void ResetCounters(){WriteCount=0;ReadCount=0;ListCount=0;}
        public ValueTask<CanonicalStoragePage<T>> ReadCollectionPageAsync<T>(string fileName,int offset,int limit,string? minimumModifiedUtc=null,CancellationToken ct=default)
        {
            var prefix=fileName switch{"quick-capture.yaml"=>"Notes/Captures/","sticky-reminders.yaml"=>"Reminders/Sticky/",_=>throw new ArgumentException("Unknown test shelf.")};
            var entries=files.Where(x=>x.Key.StartsWith(prefix,StringComparison.Ordinal)).OrderBy(x=>x.Key,StringComparer.Ordinal).ToArray();
            var selected=entries.Skip(Math.Max(0,offset)).Take(Math.Clamp(limit,1,100)).ToArray();
            var items=new List<T>();var versions=new Dictionary<string,string?>(StringComparer.Ordinal);
            foreach(var entry in selected)
            {
                var document=Yaml.Deserialize<CanonicalCollectionDocument<T>>(entry.Value.Yaml)!;
                items.Add(document.Record);versions[document.Canonical.EntityId]=entry.Value.Version;
            }
            return ValueTask.FromResult(new CanonicalStoragePage<T>(items,entries.Length,offset+items.Count<entries.Length,versions));
        }
        public string ProviderName=>"memory-test";
        public ValueTask<bool> IsReadyAsync(CancellationToken ct=default)=>ValueTask.FromResult(true);
        public ValueTask<CanonicalStorageRead> ReadAsync(string path,CancellationToken ct=default){ReadCount++;return ValueTask.FromResult(files.TryGetValue(path,out var f)?new CanonicalStorageRead(f.Yaml,f.Version):new CanonicalStorageRead(null,null));}
        public ValueTask<CanonicalStorageWrite> WriteAsync(string path,string yaml,string? expectedVersionToken,CancellationToken ct=default)
        {
            WriteCount++;
            files.TryGetValue(path,out var old);
            if((expectedVersionToken is null&&old.Version is not null)||(expectedVersionToken is not null&&old.Version!=expectedVersionToken))return ValueTask.FromResult(new CanonicalStorageWrite(false,true,old.Version));
            var version=Guid.NewGuid().ToString("N");files[path]=(yaml,version);return ValueTask.FromResult(new CanonicalStorageWrite(true,false,version));
        }
        public ValueTask DeleteAsync(string path,string? expectedVersionToken=null,CancellationToken ct=default){if(files.TryGetValue(path,out var existing)&&expectedVersionToken is not null&&existing.Version!=expectedVersionToken)throw new CanonicalConflictException(path);files.Remove(path);return ValueTask.CompletedTask;}
        public ValueTask<IReadOnlyList<string>> ListAsync(string prefix,CancellationToken ct=default){ListCount++;return ValueTask.FromResult<IReadOnlyList<string>>(files.Keys.Where(x=>x.StartsWith(prefix,StringComparison.Ordinal)).ToArray());}
    }
}

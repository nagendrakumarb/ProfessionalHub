using Avalonia; using Avalonia.Headless;
namespace OpenExamSuite.App.Headless.Tests;
public sealed class CreatorHeadlessTests {
[Fact] public void Creator_StartsOnHeadlessPlatform(){using var session=HeadlessUnitTestSession.StartNew(typeof(CreatorHeadlessEntry));session.Dispatch(()=>{Assert.NotNull(Application.Current);Assert.IsType<OpenExamSuite.Creator.App>(Application.Current);},CancellationToken.None);}
}
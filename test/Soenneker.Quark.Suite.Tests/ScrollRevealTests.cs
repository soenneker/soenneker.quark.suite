using System.Threading.Tasks;
using AwesomeAssertions;
using Bunit;
using Microsoft.Extensions.DependencyInjection;

namespace Soenneker.Quark.Suite.Tests;

public sealed class ScrollRevealTests : BunitContext
{
    public ScrollRevealTests()
    {
        Services.AddLogging();
        Services.AddDefaultQuarkOptionsAsScoped();
        Services.AddQuarkScrollRevealAsScoped();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Test]
    public async Task Shows_custom_content_while_reveal_callback_is_pending()
    {
        var completion = new TaskCompletionSource();
        var cut = Render<ScrollReveal>(p => p.Add(c => c.OnReveal, () => completion.Task)
            .Add(c => c.LoadingContent, builder => builder.AddContent(0, "Fetching templates")));

        Task reveal = cut.InvokeAsync(() => cut.Instance.NotifyReveal());
        try
        {
            cut.WaitForAssertion(() => cut.Markup.Should().Contain("Fetching templates"));
            cut.FindAll("[data-slot=spinner]").Should().BeEmpty();
        }
        finally
        {
            completion.SetResult();
            await reveal;
        }

        cut.Markup.Should().NotContain("Fetching templates");
    }

    [Test]
    public void Default_spinner_is_opt_in_and_follows_loading()
    {
        var cut = Render<ScrollReveal>(p => p.Add(c => c.Loading, true));
        cut.FindAll("[data-slot=spinner]").Should().BeEmpty();
        cut.Render(p => p.Add(c => c.ShowSpinner, true));
        cut.Find("[data-slot=spinner]").GetAttribute("aria-label").Should().Be("Loading");
        cut.Render(p => p.Add(c => c.Loading, false));
        cut.FindAll("[data-slot=spinner]").Should().BeEmpty();
    }
}

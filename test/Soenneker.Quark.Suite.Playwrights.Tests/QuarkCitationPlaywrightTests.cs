using System.Threading;
using System.Threading.Tasks;
using Microsoft.Playwright;
using Soenneker.Playwrights.Extensions.TestPages;

namespace Soenneker.Quark.Suite.Playwrights.Tests;

[ClassDataSource<QuarkPlaywrightHost>(Shared = SharedType.PerTestSession)]
public sealed class QuarkCitationPlaywrightTests : QuarkPlaywrightTest
{
    public QuarkCitationPlaywrightTests(QuarkPlaywrightHost host) : base(host)
    {
    }

    [Test]
    public async ValueTask Citation_opens_from_a_preview_or_keyboard_and_restores_focus(CancellationToken cancellationToken)
    {
        await using var session = await CreateSession(cancellationToken: cancellationToken);
        var page = session.Page;
        await page.GotoAndWaitForReady($"{BaseUrl}components/citation", static p => p.GetByRole(AriaRole.Button, new() { Name = "Wikipedia +2", Exact = true }).First);
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = "Wikipedia +2", Exact = true }).First;
        await trigger.FocusAsync();
        await trigger.PressAsync("Enter");

        var dialog = page.GetByRole(AriaRole.Dialog);
        var next = dialog.GetByRole(AriaRole.Button, new() { Name = "Next source" });
        var previous = dialog.GetByRole(AriaRole.Button, new() { Name = "Previous source" });
        await Assertions.Expect(next).ToBeFocusedAsync();
        await Assertions.Expect(previous).ToBeDisabledAsync();
        await next.PressAsync("Enter");
        await Assertions.Expect(dialog.Locator("[data-slot='citation-carousel-index']")).ToHaveTextAsync("2/3");
        await next.PressAsync("Enter");
        await Assertions.Expect(next).ToBeDisabledAsync();
        await Assertions.Expect(next).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");
        await Assertions.Expect(dialog.GetByRole(AriaRole.Link)).ToBeFocusedAsync();
        await previous.PressAsync("Enter");
        await previous.PressAsync("Enter");
        await Assertions.Expect(dialog.Locator("[data-slot='citation-carousel-index']")).ToHaveTextAsync("1/3");
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(trigger).ToBeFocusedAsync();
        await Assertions.Expect(dialog).ToHaveCountAsync(0);

        await trigger.HoverAsync();
        await Assertions.Expect(page.Locator("[data-slot='citation-carousel-index']:visible")).ToHaveCountAsync(1);
        await trigger.ClickAsync();
        await Assertions.Expect(next).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-slot='citation-carousel-index']:visible")).ToHaveCountAsync(1);
    }
}

using System.Threading.Tasks;
using System.Collections.Generic;
using AwesomeAssertions;
using Microsoft.Playwright;
using Soenneker.Playwrights.Extensions.TestPages;
using System.Threading;

namespace Soenneker.Quark.Suite.Playwrights.Tests;

[ClassDataSource<QuarkPlaywrightHost>(Shared = SharedType.PerTestSession)]
public sealed class QuarkBreadcrumbPlaywrightTests : QuarkPlaywrightTest
{
    public QuarkBreadcrumbPlaywrightTests(QuarkPlaywrightHost host) : base(host)
    {
    }

    [Test]
    public async ValueTask Breadcrumb_page_and_rtl_examples_expose_current_page_and_navigation_semantics(CancellationToken cancellationToken)
    {
        await using var session = await CreateSession(cancellationToken: cancellationToken);
        var page = session.Page;
        var consoleErrors = new List<string>();
        var sawPageError = false;

        page.Console += (_, message) =>
        {
            if (message.Type == "error")
                consoleErrors.Add(message.Text);
        };
        page.PageError += (_, _) => sawPageError = true;

        await page.GotoAndWaitForReady($"{BaseUrl}components/breadcrumb",
            static p => p.GetByRole(AriaRole.Navigation, new PageGetByRoleOptions { Name = "Basic breadcrumb", Exact = true }).First);

        var linkSection = page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Name = "Link component", Exact = true })
                              .Locator("xpath=ancestor::section[1]");
        var navigation = linkSection.Locator("[data-slot='breadcrumb']").First;
        var homeLink = navigation.GetByRole(AriaRole.Link, new LocatorGetByRoleOptions { Name = "Home", Exact = true });
        var componentsLink = navigation.GetByRole(AriaRole.Link, new LocatorGetByRoleOptions { Name = "Components", Exact = true });
        var currentPage = navigation.Locator("[data-slot='breadcrumb-page']").First;

        await Assertions.Expect(homeLink).ToHaveAttributeAsync("href", "/");
        await Assertions.Expect(componentsLink).ToHaveAttributeAsync("href", "/components");
        await Assertions.Expect(currentPage).ToHaveAttributeAsync("aria-current", "page");
        (await currentPage.EvaluateAsync<string>("element => element.tagName")).Should().Be("SPAN");
        (await currentPage.GetAttributeAsync("href")).Should().BeNull();
        (await navigation.Locator("[data-slot='breadcrumb-list']").First.GetAttributeAsync("class")).Should().Contain("gap-1.5");

        var rtlSection = page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Name = "RTL", Exact = true })
                             .Locator("xpath=ancestor::section[1]");
        var rtlNavigation = rtlSection.GetByRole(AriaRole.Navigation, new LocatorGetByRoleOptions { Name = "RTL breadcrumb", Exact = true });

        await Assertions.Expect(rtlNavigation).ToHaveAttributeAsync("dir", "rtl");
        await Assertions.Expect(rtlNavigation.GetByText("الرئيسية", new LocatorGetByTextOptions { Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(rtlNavigation.Locator("[data-slot='breadcrumb-separator']")).ToHaveCountAsync(2);

        consoleErrors.Should().BeEmpty();
        sawPageError.Should().BeFalse();
    }

    [Test]
    public async ValueTask Breadcrumb_demo_overflow_menu_opens_from_collapsed_item_and_closes_after_selection(CancellationToken cancellationToken)
    {
        await using var session = await CreateSession(cancellationToken: cancellationToken);
        var page = session.Page;
        var consoleErrors = new List<string>();
        var sawPageError = false;

        page.Console += (_, message) =>
        {
            if (message.Type == "error")
                consoleErrors.Add(message.Text);
        };
        page.PageError += (_, _) => sawPageError = true;

        await page.GotoAndWaitForReady($"{BaseUrl}components/breadcrumb",
            static p => p.GetByRole(AriaRole.Navigation, new PageGetByRoleOptions { Name = "Basic breadcrumb", Exact = true }).First);

        var section = page.Locator("section").Filter(new LocatorFilterOptions { HasText = "You can compose BreadcrumbItem with a DropdownMenu to create a dropdown in the breadcrumb." })
                          .First;
        var trigger = section.Locator("[data-slot='dropdown-menu-trigger']").First;

        await trigger.ClickAsync();

        var menu = page.GetByRole(AriaRole.Menu).Filter(new LocatorFilterOptions { HasText = "Documentation" });
        await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-haspopup", "menu");
        await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true");
        await Assertions.Expect(menu).ToBeVisibleAsync();
        await Assertions.Expect(menu).ToContainTextAsync("Themes");

        await menu.GetByRole(AriaRole.Menuitem, new LocatorGetByRoleOptions { Name = "Documentation", Exact = true }).ClickAsync();

        await Assertions.Expect(page.Locator("[role='menu']:visible")).ToHaveCountAsync(0);
        await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");

        consoleErrors.Should().BeEmpty();
        sawPageError.Should().BeFalse();
    }
}

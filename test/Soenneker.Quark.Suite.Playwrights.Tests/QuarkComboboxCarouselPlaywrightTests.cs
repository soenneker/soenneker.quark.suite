using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Playwright;
using Soenneker.Playwrights.Extensions.TestPages;
using AwesomeAssertions;
using System.Threading;

namespace Soenneker.Quark.Suite.Playwrights.Tests;

[ClassDataSource<QuarkPlaywrightHost>(Shared = SharedType.PerTestSession)]
public sealed class QuarkComboboxCarouselPlaywrightTests : QuarkPlaywrightTest
{
    public QuarkComboboxCarouselPlaywrightTests(QuarkPlaywrightHost host) : base(host)
    {
    }

    [Test]
    public async ValueTask Virtualized_combobox_scrolls_to_keyboard_selection_and_filters(CancellationToken cancellationToken)
    {
        await using var session = await CreateSession(cancellationToken: cancellationToken);
        var page = session.Page;
        await page.GotoAndWaitForReady($"{BaseUrl}components/combobox", static p => p.GetByPlaceholder("Search 1,000 options"));
        var input = page.GetByPlaceholder("Search 1,000 options");
        await input.ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Option, new() { Name = "Option 0001", Exact = true })).ToBeVisibleAsync();
        (await page.GetByRole(AriaRole.Option).CountAsync()).Should().BeLessThan(1000);
        await input.PressAsync("End");
        await Assertions.Expect(page.GetByRole(AriaRole.Option, new() { Name = "Option 1000", Exact = true })).ToBeVisibleAsync();
        await input.PressAsync("Enter");
        await Assertions.Expect(input).ToHaveValueAsync("1000");
        await input.ClickAsync();
        await input.FillAsync("0050");
        await Assertions.Expect(page.GetByRole(AriaRole.Option, new() { Name = "Option 0050", Exact = true })).ToBeVisibleAsync();
        await input.FillAsync("no matching option");
        await Assertions.Expect(page.GetByRole(AriaRole.Option)).ToHaveCountAsync(0);
    }

    [Test]
    public async ValueTask Combobox_demo_renders_without_open_disabled_results(CancellationToken cancellationToken)
    {
        await using var session = await CreateSession(cancellationToken: cancellationToken);
        var page = session.Page;

        await page.GotoAndWaitForReady(
            $"{BaseUrl}components/combobox",
            static p => p.GetByPlaceholder("Select a framework").First);

        await Assertions.Expect(page.Locator("[role='listbox'][data-state='open']")).ToHaveCountAsync(0);
    }

    [Test]
    public async ValueTask Combobox_demo_selects_clicked_option(CancellationToken cancellationToken)
    {
        await using var session = await CreateSession(cancellationToken: cancellationToken);
        var page = session.Page;

        await page.GotoAndWaitForReady(
            $"{BaseUrl}components/combobox",
            static p => p.GetByPlaceholder("Select a framework").First);

        var input = page.GetByPlaceholder("Select a framework").First;

        await input.ClickAsync();
        await page.GetByRole(AriaRole.Option, new PageGetByRoleOptions { Name = "Next.js", Exact = true }).First.ClickAsync();

        await Assertions.Expect(input).ToHaveValueAsync("Next.js");
        await Assertions.Expect(page.Locator("[role='listbox'][data-state='open']")).ToHaveCountAsync(0);

        await input.ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Option)).ToHaveCountAsync(FrameworkOptions.Length);
    }

    [Test]
    public async ValueTask Combobox_demo_matches_shadcn_popup_input_group_and_custom_item_examples(CancellationToken cancellationToken)
    {
        await using var session = await CreateSession(cancellationToken: cancellationToken);
        var page = session.Page;

        await page.GotoAndWaitForReady(
            $"{BaseUrl}components/combobox",
            static p => p.GetByPlaceholder("Select a framework").First);

        await page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Name = "Popup", Exact = true }).ScrollIntoViewIfNeededAsync();
        var popupTrigger = page.Locator("button[aria-haspopup='dialog']").Filter(new LocatorFilterOptions { HasText = "Select country" }).First;
        await popupTrigger.ScrollIntoViewIfNeededAsync();

        await Assertions.Expect(popupTrigger).ToContainTextAsync("Select country");
        await popupTrigger.ClickAsync();
        var popupContent = page.Locator("[data-slot='combobox-content'][data-state='open']").First;
        await Assertions.Expect(popupContent.GetByRole(AriaRole.Combobox)).ToBeFocusedAsync();
        var options = popupContent.GetByRole(AriaRole.Listbox);
        await Assertions.Expect(options).ToHaveCountAsync(1);
        var listId = await options.GetAttributeAsync("id");
        listId.Should().NotBeNullOrEmpty();
        await Assertions.Expect(popupContent.GetByRole(AriaRole.Combobox)).ToHaveAttributeAsync("aria-controls", listId!);
        await Assertions.Expect(options.GetByRole(AriaRole.Combobox)).ToHaveCountAsync(0);
        await Assertions.Expect(popupContent).ToHaveAttributeAsync("data-side", "bottom");
        await Assertions.Expect(page.GetByRole(AriaRole.Option, new PageGetByRoleOptions { Name = "Select country", Exact = true })).ToBeVisibleAsync();

        await popupContent.Locator("input[placeholder='Search']").First.FillAsync("arg");
        await Assertions.Expect(popupContent).ToHaveAttributeAsync("data-side", "bottom");
        var popupTriggerBox = await popupTrigger.BoundingBoxAsync();
        var popupContentBox = await popupContent.BoundingBoxAsync();
        popupTriggerBox.Should().NotBeNull();
        popupContentBox.Should().NotBeNull();
        popupContentBox!.Y.Should().BeGreaterThan(popupTriggerBox!.Y + popupTriggerBox.Height - 1);

        await page.Keyboard.PressAsync("Escape");

        await page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Name = "Input Group", Exact = true }).ScrollIntoViewIfNeededAsync();
        var inputGroupInput = page.GetByPlaceholder("Select a timezone").Last;
        var inputGroupControl = inputGroupInput.Locator("xpath=ancestor::*[@data-combobox-slot='combobox-control'][1]");

        await inputGroupInput.ClickAsync();
        var inputGroupPopup = page.Locator("[data-slot='combobox-content'][data-state='open']").First;
        var inputGroupList = inputGroupPopup.Locator("[data-slot='combobox-list']");

        foreach (var timezone in ExpandedTimezoneOptions)
            await Assertions.Expect(page.GetByRole(AriaRole.Option, new PageGetByRoleOptions { Name = timezone, Exact = true })).ToBeVisibleAsync();

        var inputGroupBox = await inputGroupControl.BoundingBoxAsync();
        var popupBox = await inputGroupPopup.BoundingBoxAsync();
        var listBox = await inputGroupList.BoundingBoxAsync();
        inputGroupBox.Should().NotBeNull();
        popupBox.Should().NotBeNull();
        listBox.Should().NotBeNull();
        popupBox!.X.Should().BeApproximately(inputGroupBox!.X, 2);
        popupBox.Height.Should().BeLessThan(360);
        listBox!.Height.Should().BeLessThan(300);
        (popupBox.Height - listBox.Height).Should().BeLessThan(56);

        await page.Keyboard.PressAsync("Escape");

        await page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Name = "Custom Items", Exact = true }).ScrollIntoViewIfNeededAsync();
        await page.GetByPlaceholder("Search countries...").First.ClickAsync();

        var argentina = page.GetByRole(AriaRole.Option, new PageGetByRoleOptions { NameRegex = new Regex(@"Argentina\s+South America \(ar\)") }).First;
        await Assertions.Expect(argentina.Locator("[data-slot='item']")).ToHaveAttributeAsync("data-size", "xs");
        await Assertions.Expect(argentina.Locator("[data-slot='item']")).ToHaveClassAsync(new Regex(@"(^|\s)p-0(\s|$)"));
    }

    [Test]
    public async ValueTask Combobox_invalid_demo_matches_shadcn_simple_example_and_ring(CancellationToken cancellationToken)
    {
        await using var session = await CreateSession(cancellationToken: cancellationToken);
        var page = session.Page;

        await page.GotoAndWaitForReady(
            $"{BaseUrl}components/combobox",
            static p => p.GetByPlaceholder("Select a framework").First);

        await page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Name = "Invalid", Exact = true }).ScrollIntoViewIfNeededAsync();
        var invalidInput = page.Locator("input[aria-invalid='true'][placeholder='Select a framework']");
        var invalidControl = invalidInput.Locator("xpath=ancestor::*[@data-combobox-slot='combobox-control'][1]");

        await Assertions.Expect(invalidInput).ToHaveCountAsync(1);
        await Assertions.Expect(invalidInput).ToHaveAttributeAsync("aria-invalid", "true");
        await Assertions.Expect(invalidInput).ToHaveValueAsync(string.Empty);
        await Assertions.Expect(invalidControl).ToHaveClassAsync(new Regex(@"(^|\s)has-\[\[data-slot\]\[aria-invalid=true\]\]:ring-3(\s|$)"));
        await Assertions.Expect(page.GetByText("This field is required.", new PageGetByTextOptions { Exact = true })).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByText("Please select a valid framework.", new PageGetByTextOptions { Exact = true })).ToHaveCountAsync(0);
    }

    private static readonly string[] FrameworkOptions =
    [
        "Next.js",
        "SvelteKit",
        "Nuxt.js",
        "Remix",
        "Astro"
    ];

    private static readonly string[] ExpandedTimezoneOptions =
    [
        "(GMT-5) Toronto",
        "(GMT-8) Vancouver",
        "(GMT-3) São Paulo",
        "(GMT+1) Rome",
        "(GMT+1) Madrid",
        "(GMT+1) Amsterdam",
        "(GMT+8) Shanghai",
        "(GMT+4) Dubai",
        "(GMT+9) Seoul"
    ];

    [Test]
    public async ValueTask Carousel_demo_advances_and_disables_navigation_at_bounds(CancellationToken cancellationToken)
    {
        await using var session = await CreateSession(cancellationToken: cancellationToken);
        var page = session.Page;
        List<string> consoleErrors = [];
        var sawPageError = false;

        page.Console += (_, message) =>
        {
            if (message.Type == "error")
                consoleErrors.Add(message.Text);
        };

        page.PageError += (_, _) => sawPageError = true;

        await page.GotoAndWaitForReady(
            $"{BaseUrl}components/carousel",
            static p => p.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Next slide", Exact = true }).First);

        var demo = page.Locator("section").Filter(new LocatorFilterOptions { HasText = "A carousel with motion and swipe built using Embla." }).First;
        var previous = demo.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Previous slide", Exact = true });
        var next = demo.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Next slide", Exact = true });
        var track = demo.Locator("[data-slot='carousel-content'] > div").First;

        await Assertions.Expect(previous).ToBeDisabledAsync();
        await AssertHorizontalCarouselTrackStyle(track, shouldBeAtStart: true);

        await next.ClickAsync();
        await Assertions.Expect(previous).ToBeEnabledAsync();
        await AssertHorizontalCarouselTrackStyle(track, shouldBeAtStart: false);

        for (var i = 0; i < 3; i++)
            await next.ClickAsync();

        await Assertions.Expect(next).ToBeDisabledAsync();
        await AssertHorizontalCarouselTrackStyle(track, shouldBeAtStart: false);

        sawPageError.Should().BeFalse();
        consoleErrors.Should().BeEmpty();
    }

    [Test]
    public async ValueTask Carousel_navigation_buttons_update_track_on_every_enabled_click(CancellationToken cancellationToken)
    {
        await using var session = await CreateSession(cancellationToken: cancellationToken);
        var page = session.Page;

        await page.GotoAndWaitForReady(
            $"{BaseUrl}components/carousel",
            static p => p.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Next slide", Exact = true }).First);

        var demo = page.Locator("section").Filter(new LocatorFilterOptions { HasText = "A carousel with motion and swipe built using Embla." }).First;
        var previous = demo.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Previous slide", Exact = true });
        var next = demo.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Next slide", Exact = true });
        var track = demo.Locator("[data-slot='carousel-content'] > div").First;

        for (var i = 0; i < 4; i++)
            await AssertClickChangesTrackStyle(next, track);

        await Assertions.Expect(next).ToBeDisabledAsync();

        for (var i = 0; i < 4; i++)
            await AssertClickChangesTrackStyle(previous, track);

        await Assertions.Expect(previous).ToBeDisabledAsync();
    }

    [Test]
    public async ValueTask Carousel_demo_matches_shadcn_markup_and_keyboard_axis_behavior(CancellationToken cancellationToken)
    {
        await using var session = await CreateSession(cancellationToken: cancellationToken);
        var page = session.Page;
        List<string> consoleErrors = [];
        var sawPageError = false;

        page.Console += (_, message) =>
        {
            if (message.Type == "error")
                consoleErrors.Add(message.Text);
        };

        page.PageError += (_, _) => sawPageError = true;

        await page.GotoAndWaitForReady(
            $"{BaseUrl}components/carousel",
            static p => p.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Next slide", Exact = true }).First);

        var defaultSection = page.Locator("section").Filter(new LocatorFilterOptions { HasText = "A carousel with motion and swipe built using Embla." }).First;
        var carousel = defaultSection.Locator("[data-slot='carousel']").First;
        var item = defaultSection.Locator("[data-slot='carousel-item']").First;
        var next = defaultSection.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Next slide", Exact = true });
        var track = defaultSection.Locator("[data-slot='carousel-content'] > div").First;

        await Assertions.Expect(carousel).ToHaveAttributeAsync("role", "region");
        await Assertions.Expect(carousel).ToHaveAttributeAsync("aria-roledescription", "carousel");
        await Assertions.Expect(item).ToHaveAttributeAsync("role", "group");
        await Assertions.Expect(item).ToHaveAttributeAsync("aria-roledescription", "slide");

        await next.FocusAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await AssertHorizontalCarouselTrackStyle(track, shouldBeAtStart: false);

        var spacingSection = page.Locator("section").Filter(new LocatorFilterOptions { HasText = "To set the spacing between the items, we use a padding utility on CarouselItem and a negative margin on CarouselContent." }).First;
        var spacingViewport = spacingSection.Locator("[data-slot='carousel-content']").First;
        var spacingTrack = spacingSection.Locator("[data-slot='carousel-content'] > div").First;

        await Assertions.Expect(spacingViewport).ToHaveClassAsync(new Regex(@"(^|\s)overflow-hidden(\s|$)"));
        await Assertions.Expect(spacingTrack).ToHaveClassAsync(new Regex(@"(^|\s)flex(\s|$)"));
        await Assertions.Expect(spacingTrack).ToHaveClassAsync(new Regex(@"(^|\s)-ml-1(\s|$)"));

        var verticalSection = page.Locator("section").Filter(new LocatorFilterOptions { HasText = "Use the orientation prop to set the orientation of the carousel." }).First;
        var verticalCarousel = verticalSection.Locator("[data-slot='carousel']").First;
        var verticalTrack = verticalSection.Locator("[data-slot='carousel-content'] > div").First;
        var verticalNext = verticalSection.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Next slide", Exact = true });

        (await verticalCarousel.GetAttributeAsync("data-orientation")).Should().BeNull();
        await Assertions.Expect(verticalTrack).ToHaveClassAsync(new Regex(@"(^|\s)flex-col(\s|$)"));
        await verticalNext.ClickAsync();
        await AssertVerticalCarouselTrackStyle(verticalTrack, shouldBeAtStart: false);

        sawPageError.Should().BeFalse();
        consoleErrors.Should().BeEmpty();
    }

    [Test]
    public async ValueTask Carousel_api_demo_reports_selected_slide(CancellationToken cancellationToken)
    {
        await using var session = await CreateSession(cancellationToken: cancellationToken);
        var page = session.Page;

        await page.GotoAndWaitForReady(
            $"{BaseUrl}components/carousel",
            static p => p.GetByText("Slide 1 of 5", new PageGetByTextOptions { Exact = true }).And(p.Locator("div")));

        var apiSection = page.Locator("section").Filter(new LocatorFilterOptions { HasText = "Use a state and the setApi props to get an instance of the carousel API." }).First;
        var apiNext = apiSection.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Next slide", Exact = true });

        await apiNext.ClickAsync();
        await Assertions.Expect(apiSection).ToContainTextAsync("Slide 2 of 5");
    }

    [Test]
    public async ValueTask Carousel_viewport_drag_advances_horizontal_and_vertical_slides(CancellationToken cancellationToken)
    {
        await using var session = await CreateSession(cancellationToken: cancellationToken);
        var page = session.Page;

        await page.GotoAndWaitForReady(
            $"{BaseUrl}components/carousel",
            static p => p.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Next slide", Exact = true }).First);

        var defaultSection = page.Locator("section").Filter(new LocatorFilterOptions { HasText = "A carousel with motion and swipe built using Embla." }).First;
        var defaultViewport = defaultSection.Locator("[data-slot='carousel-content']").First;
        var defaultTrack = defaultSection.Locator("[data-slot='carousel-content'] > div").First;
        await defaultViewport.ScrollIntoViewIfNeededAsync();
        var defaultBox = await defaultViewport.BoundingBoxAsync();
        defaultBox.Should().NotBeNull();

        await page.Mouse.MoveAsync((float)(defaultBox!.X + defaultBox.Width * 0.75), (float)(defaultBox.Y + defaultBox.Height / 2));
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync((float)(defaultBox.X + defaultBox.Width * 0.25), (float)(defaultBox.Y + defaultBox.Height / 2));
        await page.Mouse.UpAsync();

        await AssertHorizontalCarouselTrackStyle(defaultTrack, shouldBeAtStart: false);

        var verticalSection = page.Locator("section").Filter(new LocatorFilterOptions { HasText = "Use the orientation prop to set the orientation of the carousel." }).First;
        var verticalViewport = verticalSection.Locator("[data-slot='carousel-content']").First;
        var verticalTrack = verticalSection.Locator("[data-slot='carousel-content'] > div").First;
        await verticalViewport.ScrollIntoViewIfNeededAsync();
        var verticalBox = await verticalViewport.BoundingBoxAsync();
        verticalBox.Should().NotBeNull();

        await page.Mouse.MoveAsync((float)(verticalBox!.X + verticalBox.Width / 2), (float)(verticalBox.Y + verticalBox.Height * 0.75));
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync((float)(verticalBox.X + verticalBox.Width / 2), (float)(verticalBox.Y + verticalBox.Height * 0.25));
        await page.Mouse.UpAsync();

        await AssertVerticalCarouselTrackStyle(verticalTrack, shouldBeAtStart: false);
    }

    private static async Task AssertHorizontalCarouselTrackStyle(ILocator track, bool shouldBeAtStart)
    {
        var style = await track.GetAttributeAsync("style");

        style.Should().Contain("transition: transform 300ms ease-in-out");
        style.Should().Contain("will-change: transform");
        style.Should().MatchRegex(shouldBeAtStart
            ? @"transform:\s*translate3d\(0px,\s*0px,\s*0px\)"
            : @"transform:\s*translate3d\(-[1-9]\d*(?:\.\d+)?px,\s*0px,\s*0px\)");
    }

    private static async Task AssertVerticalCarouselTrackStyle(ILocator track, bool shouldBeAtStart)
    {
        var style = await track.GetAttributeAsync("style");

        style.Should().Contain("transition: transform 300ms ease-in-out");
        style.Should().Contain("will-change: transform");
        style.Should().MatchRegex(shouldBeAtStart
            ? @"transform:\s*translate3d\(0px,\s*0px,\s*0px\)"
            : @"transform:\s*translate3d\(0px,\s*-[1-9]\d*(?:\.\d+)?px,\s*0px\)");
    }

    private static async Task AssertClickChangesTrackStyle(ILocator button, ILocator track)
    {
        var before = await track.GetAttributeAsync("style");

        await button.ClickAsync();

        await Assertions.Expect(track).Not.ToHaveAttributeAsync("style", before ?? string.Empty);
    }
}

using System.Collections.Generic;
using System.Threading.Tasks;
using AwesomeAssertions;
using Microsoft.Playwright;
using Soenneker.Playwrights.Extensions.TestPages;
using System.Threading;

namespace Soenneker.Quark.Suite.Playwrights.Tests;

[ClassDataSource<QuarkPlaywrightHost>(Shared = SharedType.PerTestSession)]
public sealed class QuarkCalendarPlaywrightTests : QuarkPlaywrightTest
{
    public QuarkCalendarPlaywrightTests(QuarkPlaywrightHost host) : base(host)
    {
    }

    [Test]
    public async ValueTask Calendar_demo_matches_shadcn_daypicker_surface_and_selects_dates_without_errors(CancellationToken cancellationToken)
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
            $"{BaseUrl}components/calendar",
            static p => p.Locator("[data-slot='calendar']").First);

        var calendar = page.Locator("[data-slot='calendar']").First;
        await Assertions.Expect(calendar).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("(^| )p-2( |$)"));
        await Assertions.Expect(calendar).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("\\[--cell-size:--spacing\\(7\\)\\]"));
        await Assertions.Expect(calendar.GetByRole(AriaRole.Grid)).ToBeVisibleAsync();

        var monthDropdown = calendar.Locator("select.rdp-months_dropdown");
        var dropdownRoot = calendar.Locator(".rdp-dropdown_root").First;
        await Assertions.Expect(monthDropdown).ToHaveAttributeAsync("aria-label", "Choose the Month");
        await Assertions.Expect(dropdownRoot).ToBeVisibleAsync();

        var target = calendar.Locator("[data-day]:not([data-disabled])").First;

        await target.ClickAsync();

        await Assertions.Expect(target).ToHaveAttributeAsync("data-selected", "true");
        var targetLabel = await target.Locator("button").First.GetAttributeAsync("aria-label");
        targetLabel.Should().NotBeNullOrWhiteSpace();

        var presets = page.Locator("[data-slot='calendar']").Nth(5);
        var presetFooter = presets.Locator("xpath=ancestor::*[@data-slot='card'][1]//*[@data-slot='card-footer']");
        var presetLabels = new[] { "Today", "Tomorrow", "In 3 days", "In a week", "In 2 weeks" };

        await Assertions.Expect(presetFooter).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("(^| )bg-card!( |$)"));

        foreach (var presetLabel in presetLabels)
        {
            var presetButton = page.GetByRole(AriaRole.Button, new() { Name = presetLabel, Exact = true });
            await Assertions.Expect(presetButton).ToBeVisibleAsync();
            await Assertions.Expect(presetButton).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("(^| )flex-1( |$)"));
            await Assertions.Expect(presetButton).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("(^| )h-7( |$)"));
        }

        await page.GetByRole(AriaRole.Button, new() { Name = "Tomorrow", Exact = true }).ClickAsync();
        await Assertions.Expect(presets.Locator("td[data-selected='true']")).ToHaveCountAsync(1);

        sawPageError.Should().BeFalse();
        consoleErrors.Should().BeEmpty();
    }

    [Test]
    public async ValueTask Date_picker_time_input_accepts_24_hour_keyboard_entry(CancellationToken cancellationToken)
    {
        await using var session = await CreateSession(cancellationToken: cancellationToken);
        var page = session.Page;

        await page.GotoAndWaitForReady(
            $"{BaseUrl}components/date-picker",
            static p => p.Locator("#time-picker-optional"));

        var timeInput = page.Locator("#time-picker-optional");
        await Assertions.Expect(timeInput).ToHaveAttributeAsync("type", "time");
        await Assertions.Expect(timeInput).ToHaveAttributeAsync("step", "1");

        await timeInput.ClickAsync(new LocatorClickOptions { Position = new Position { X = 15, Y = 15 } });
        await page.Keyboard.TypeAsync("19");

        await Assertions.Expect(timeInput).ToHaveValueAsync("19:30:00");
    }

    [Test]
    public async ValueTask Date_picker_triggers_open_calendar_on_pointer_down(CancellationToken cancellationToken)
    {
        await using var session = await CreateSession(cancellationToken: cancellationToken);
        var page = session.Page;

        await page.GotoAndWaitForReady(
            $"{BaseUrl}components/date-picker",
            static p => p.Locator("#date-picker-simple"));

        await AssertPopoverOpensOnPointerDown(page, "#date-picker-simple");
        await AssertPopoverOpensOnPointerDown(page, "#date-picker-range");
        await AssertPopoverOpensOnPointerDown(page, "#date");
        await AssertPopoverOpensOnPointerDown(page, "#date-picker-subscription");
        await AssertPopoverOpensOnPointerDown(page, "#date-picker-optional");
        await AssertPopoverOpensOnPointerDown(page, "#date-picker-natural-language");
    }

    private static async Task AssertPopoverOpensOnPointerDown(IPage page, string selector)
    {
        var trigger = page.Locator(selector);
        await Assertions.Expect(trigger).ToBeVisibleAsync();
        await trigger.ScrollIntoViewIfNeededAsync();
        await trigger.DispatchEventAsync("pointerdown", new { button = 0, ctrlKey = false });
        await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true");
        var contentId = await trigger.GetAttributeAsync("aria-controls");
        contentId.Should().NotBeNullOrWhiteSpace();

        var openPopover = page.Locator($"#{contentId}[data-state='open']");
        await Assertions.Expect(openPopover).ToHaveCountAsync(1);

        await trigger.DispatchEventAsync("pointerdown", new { button = 0, ctrlKey = false });

        await Assertions.Expect(openPopover).ToHaveCountAsync(0);
    }
}

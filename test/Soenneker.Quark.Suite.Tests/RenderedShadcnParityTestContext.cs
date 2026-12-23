using Bunit;
using System;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Soenneker.Blazor.C15t.Abstract;
using Soenneker.Blazor.C15t.Models;
using Soenneker.Blazor.Utils.Clipboard.Abstract;
using Soenneker.Blazor.Utils.Clipboard.Dtos;
using Soenneker.Blazor.Utils.Clipboard.Enums;
using Soenneker.Blazor.MockJsRuntime.Registrars;
using Soenneker.Bradix;
using Soenneker.Quark.Gen.Lucide.Abstractions;
using Soenneker.Quark.Gen.SimpleIcons.Abstractions;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Soenneker.Quark.Suite.Tests;

public sealed partial class RenderedShadcnParityTests : BunitContext
{
    public RenderedShadcnParityTests()
    {
        Services.AddQuarkLocalizationAsScoped();
        Services.AddSingleton<IWorkflowInteractionInterop, WorkflowInteractionTestInterop>();
        Services.AddSingleton<IVirtualViewportInterop, WorkflowViewportTestInterop>();
        Services.AddSingleton<IQuarkViewStore, WorkflowViewStore>();
        JSInterop.Mode = JSRuntimeMode.Loose;

        var module = JSInterop.SetupModule("./_content/Soenneker.Bradix.Suite/js/bradix.js");
        module.SetupVoid("mountPortal", _ => true).SetVoidResult();
        module.SetupVoid("unmountPortal", _ => true).SetVoidResult();
        module.SetupVoid("registerDelegatedInteraction", _ => true).SetVoidResult();
        module.SetupVoid("unregisterDelegatedInteraction", _ => true).SetVoidResult();
        module.SetupVoid("registerLabelTextSelectionGuard", _ => true).SetVoidResult();
        module.SetupVoid("unregisterLabelTextSelectionGuard", _ => true).SetVoidResult();
        module.SetupVoid("registerPresence", _ => true).SetVoidResult();
        module.SetupVoid("unregisterPresence", _ => true).SetVoidResult();
        module.SetupVoid("registerRovingFocusNavigationKeys", _ => true).SetVoidResult();
        module.SetupVoid("unregisterRovingFocusNavigationKeys", _ => true).SetVoidResult();
        module.SetupVoid("observeCollapsibleContent", _ => true).SetVoidResult();
        module.SetupVoid("unobserveCollapsibleContent", _ => true).SetVoidResult();
        module.SetupVoid("registerDismissableLayerBranch", _ => true).SetVoidResult();
        module.SetupVoid("unregisterDismissableLayerBranch", _ => true).SetVoidResult();
        module.SetupVoid("registerSelectBubbleInput", _ => true).SetVoidResult();
        module.SetupVoid("unregisterSelectBubbleInput", _ => true).SetVoidResult();
        module.SetupVoid("syncSelectBubbleInputValue", _ => true).SetVoidResult();
        module.SetupVoid("registerSelectViewport", _ => true).SetVoidResult();
        module.SetupVoid("unregisterSelectViewport", _ => true).SetVoidResult();
        module.SetupVoid("scrollSelectViewportByItem", _ => true).SetVoidResult();
        module.SetupVoid("registerSelectContentPointerTracker", _ => true).SetVoidResult();
        module.SetupVoid("unregisterSelectContentPointerTracker", _ => true).SetVoidResult();
        module.SetupVoid("registerMenubarDocumentDismiss", _ => true).SetVoidResult();
        module.SetupVoid("unregisterMenubarDocumentDismiss", _ => true).SetVoidResult();
        module.SetupVoid("registerNavigationMenuTriggerInteraction", _ => true).SetVoidResult();
        module.SetupVoid("unregisterNavigationMenuTriggerInteraction", _ => true).SetVoidResult();
        module.SetupVoid("registerRadioGroupItemKeys", _ => true).SetVoidResult();
        module.SetupVoid("unregisterRadioGroupItemKeys", _ => true).SetVoidResult();
        module.SetupVoid("registerSliderPointerBridge", _ => true).SetVoidResult();
        module.SetupVoid("unregisterSliderPointerBridge", _ => true).SetVoidResult();
        module.SetupVoid("syncInputValue", _ => true).SetVoidResult();
        module.SetupVoid("registerAssociatedFormReset", _ => true).SetVoidResult();
        module.SetupVoid("unregisterAssociatedFormReset", _ => true).SetVoidResult();
        module.SetupVoid("registerOneTimePasswordInput", _ => true).SetVoidResult();
        module.SetupVoid("unregisterOneTimePasswordInput", _ => true).SetVoidResult();
        module.SetupVoid("registerCheckboxRoot", _ => true).SetVoidResult();
        module.SetupVoid("unregisterCheckboxRoot", _ => true).SetVoidResult();
        module.SetupVoid("registerScrollAreaViewport", _ => true).SetVoidResult();
        module.SetupVoid("unregisterScrollAreaViewport", _ => true).SetVoidResult();
        module.SetupVoid("registerScrollAreaRoot", _ => true).SetVoidResult();
        module.SetupVoid("unregisterScrollAreaRoot", _ => true).SetVoidResult();
        module.SetupVoid("registerScrollAreaScrollbar", _ => true).SetVoidResult();
        module.SetupVoid("unregisterScrollAreaScrollbar", _ => true).SetVoidResult();
        module.SetupVoid("registerDismissableLayer", _ => true).SetVoidResult();
        module.SetupVoid("unregisterDismissableLayer", _ => true).SetVoidResult();
        module.SetupVoid("updateFocusScope", _ => true).SetVoidResult();
        module.SetupVoid("registerFocusScope", _ => true).SetVoidResult();
        module.SetupVoid("unregisterFocusScope", _ => true).SetVoidResult();
        module.SetupVoid("registerFocusGuards", _ => true).SetVoidResult();
        module.SetupVoid("unregisterFocusGuards", _ => true).SetVoidResult();
        module.SetupVoid("registerHideOthers", _ => true).SetVoidResult();
        module.SetupVoid("unregisterHideOthers", _ => true).SetVoidResult();
        module.SetupVoid("registerRemoveScroll", _ => true).SetVoidResult();
        module.SetupVoid("unregisterRemoveScroll", _ => true).SetVoidResult();
        module.SetupVoid("registerTooltipTrigger", _ => true).SetVoidResult();
        module.SetupVoid("unregisterTooltipTrigger", _ => true).SetVoidResult();
        module.SetupVoid("registerTooltipContent", _ => true).SetVoidResult();
        module.SetupVoid("unregisterTooltipContent", _ => true).SetVoidResult();
        module.SetupVoid("disableHoverCardContentTabNavigation", _ => true).SetVoidResult();
        module.SetupVoid("registerHoverCardSelectionContainment", _ => true).SetVoidResult();
        module.SetupVoid("unregisterHoverCardSelectionContainment", _ => true).SetVoidResult();
        module.SetupVoid("registerPopperContent", _ => true).SetVoidResult();
        module.SetupVoid("registerPopperContentBySelector", _ => true).SetVoidResult();
        module.SetupVoid("unregisterPopperContent", _ => true).SetVoidResult();
        module.SetupVoid("updatePopperContent", _ => true).SetVoidResult();
        module.Setup<string>("getTextContent", _ => true).SetResult(string.Empty);
        module.Setup<bool>("isFormControl", _ => true).SetResult(false);
        module.Setup<bool>("isDirectionRtl", _ => true).SetResult(false);
        module.Setup<bool>("isKeyboardInteractionMode", _ => true).SetResult(false);

        var formsModule = JSInterop.SetupModule("./_content/Soenneker.Bradix.Suite/js/bradix/forms.js");
        formsModule.Setup<bool>("isFormControl", _ => true).SetResult(false);
        formsModule.SetupVoid("registerRadioGroupItemKeys", _ => true).SetVoidResult();
        formsModule.SetupVoid("unregisterRadioGroupItemKeys", _ => true).SetVoidResult();
        formsModule.SetupVoid("syncInputValue", _ => true).SetVoidResult();
        formsModule.SetupVoid("registerAssociatedFormReset", _ => true).SetVoidResult();
        formsModule.SetupVoid("unregisterAssociatedFormReset", _ => true).SetVoidResult();
        formsModule.SetupVoid("registerSelectBubbleInput", _ => true).SetVoidResult();
        formsModule.SetupVoid("unregisterSelectBubbleInput", _ => true).SetVoidResult();
        formsModule.SetupVoid("syncSelectBubbleInputValue", _ => true).SetVoidResult();

        var scrollAreaModule = JSInterop.SetupModule("./_content/Soenneker.Bradix.Suite/js/bradix/scrollArea.js");
        scrollAreaModule.SetupVoid("registerScrollAreaViewport", _ => true).SetVoidResult();
        scrollAreaModule.SetupVoid("unregisterScrollAreaViewport", _ => true).SetVoidResult();
        scrollAreaModule.SetupVoid("registerScrollAreaRoot", _ => true).SetVoidResult();
        scrollAreaModule.SetupVoid("unregisterScrollAreaRoot", _ => true).SetVoidResult();
        scrollAreaModule.SetupVoid("registerScrollAreaScrollbar", _ => true).SetVoidResult();
        scrollAreaModule.SetupVoid("unregisterScrollAreaScrollbar", _ => true).SetVoidResult();

        var dismissableLayerModule = JSInterop.SetupModule("./_content/Soenneker.Bradix.Suite/js/bradix/dismissableLayer.js");
        dismissableLayerModule.SetupVoid("registerDismissableLayerBranch", _ => true).SetVoidResult();
        dismissableLayerModule.SetupVoid("unregisterDismissableLayerBranch", _ => true).SetVoidResult();
        dismissableLayerModule.SetupVoid("registerDismissableLayer", _ => true).SetVoidResult();
        dismissableLayerModule.SetupVoid("unregisterDismissableLayer", _ => true).SetVoidResult();

        var rovingFocusModule = JSInterop.SetupModule("./_content/Soenneker.Bradix.Suite/js/bradix/rovingFocus.js");
        rovingFocusModule.SetupVoid("registerRovingFocusNavigationKeys", _ => true).SetVoidResult();
        rovingFocusModule.SetupVoid("unregisterRovingFocusNavigationKeys", _ => true).SetVoidResult();

        var portalModule = JSInterop.SetupModule("./_content/Soenneker.Bradix.Suite/js/bradix/portal.js");
        portalModule.SetupVoid("mountPortal", _ => true).SetVoidResult();
        portalModule.SetupVoid("unmountPortal", _ => true).SetVoidResult();

        var delegatedInteractionModule = JSInterop.SetupModule("./_content/Soenneker.Bradix.Suite/js/bradix/delegatedInteraction.js");
        delegatedInteractionModule.SetupVoid("registerDelegatedInteraction", _ => true).SetVoidResult();
        delegatedInteractionModule.SetupVoid("unregisterDelegatedInteraction", _ => true).SetVoidResult();

        var selectModule = JSInterop.SetupModule("./_content/Soenneker.Bradix.Suite/js/bradix/select.js");
        selectModule.SetupVoid("registerSelectBubbleInput", _ => true).SetVoidResult();
        selectModule.SetupVoid("unregisterSelectBubbleInput", _ => true).SetVoidResult();
        selectModule.SetupVoid("syncSelectBubbleInputValue", _ => true).SetVoidResult();
        selectModule.SetupVoid("registerSelectViewport", _ => true).SetVoidResult();
        selectModule.SetupVoid("unregisterSelectViewport", _ => true).SetVoidResult();
        selectModule.SetupVoid("scrollSelectViewportByItem", _ => true).SetVoidResult();
        selectModule.SetupVoid("registerSelectContentPointerTracker", _ => true).SetVoidResult();
        selectModule.SetupVoid("unregisterSelectContentPointerTracker", _ => true).SetVoidResult();

        var resourceLoaderModule = JSInterop.SetupModule("./_content/Soenneker.Blazor.Utils.ResourceLoader/js/resourceloader.min.js");
        resourceLoaderModule.SetupVoid("loadScript", _ => true).SetVoidResult();
        resourceLoaderModule.SetupVoid("loadStyle", _ => true).SetVoidResult();

        var creditCardsModule = JSInterop.SetupModule("_content/Soenneker.Blazor.CreditCards/js/creditcardsinterop.js");
        creditCardsModule.SetupVoid("create", _ => true).SetVoidResult();
        creditCardsModule.SetupVoid("updateCardStyle", _ => true).SetVoidResult();
        creditCardsModule.SetupVoid("dispose", _ => true).SetVoidResult();

        var jsVariableModule = JSInterop.SetupModule("./_content/Soenneker.Blazor.Utils.JsVariable/js/jsvariableinterop.js");
        jsVariableModule.Setup<bool>("isVariableAvailable", _ => true).SetResult(true);
        jsVariableModule.SetupVoid("waitForVariable", _ => true).SetVoidResult();
        jsVariableModule.SetupVoid("cancelWaitForVariable", _ => true).SetVoidResult();

        var sidebarModule = JSInterop.SetupModule("./_content/Soenneker.Quark.Suite/js/sidebarinterop.js");
        sidebarModule.Setup<bool?>("getSidebarState", _ => true).SetResult(null);
        sidebarModule.SetupVoid("initializeSidebar", _ => true).SetVoidResult();
        sidebarModule.SetupVoid("saveSidebarState", _ => true).SetVoidResult();
        sidebarModule.SetupVoid("cleanup", _ => true).SetVoidResult();

        var promptInputModule = JSInterop.SetupModule("./_content/Soenneker.Quark.Suite/js/promptinputinterop.js");
        promptInputModule.SetupVoid("registerTextarea", _ => true).SetVoidResult();
        promptInputModule.SetupVoid("unregisterTextarea", _ => true).SetVoidResult();
        promptInputModule.SetupVoid("registerAttachments", _ => true).SetVoidResult();
        promptInputModule.SetupVoid("unregisterAttachments", _ => true).SetVoidResult();
        promptInputModule.SetupVoid("openFileDialog", _ => true).SetVoidResult();
        promptInputModule.SetupVoid("registerAttachmentsById", _ => true).SetVoidResult();
        promptInputModule.SetupVoid("unregisterAttachmentsById", _ => true).SetVoidResult();
        promptInputModule.SetupVoid("openFileDialogById", _ => true).SetVoidResult();

        var threadModule = JSInterop.SetupModule("./_content/Soenneker.Quark.Suite/js/threadinterop.js");
        threadModule.SetupVoid("initialize", _ => true).SetVoidResult();
        threadModule.SetupVoid("scrollToBottom", _ => true).SetVoidResult();
        threadModule.SetupVoid("dispose", _ => true).SetVoidResult();

        JSInterop.SetupVoid("registerDismissableLayerBranch", _ => true).SetVoidResult();
        JSInterop.SetupVoid("unregisterDismissableLayerBranch", _ => true).SetVoidResult();
        JSInterop.SetupVoid("registerSelectBubbleInput", _ => true).SetVoidResult();
        JSInterop.SetupVoid("unregisterSelectBubbleInput", _ => true).SetVoidResult();
        JSInterop.SetupVoid("syncSelectBubbleInputValue", _ => true).SetVoidResult();
        JSInterop.SetupVoid("registerSelectViewport", _ => true).SetVoidResult();
        JSInterop.SetupVoid("unregisterSelectViewport", _ => true).SetVoidResult();
        JSInterop.SetupVoid("scrollSelectViewportByItem", _ => true).SetVoidResult();
        JSInterop.SetupVoid("registerSelectContentPointerTracker", _ => true).SetVoidResult();
        JSInterop.SetupVoid("unregisterSelectContentPointerTracker", _ => true).SetVoidResult();
        JSInterop.SetupVoid("registerMenubarDocumentDismiss", _ => true).SetVoidResult();
        JSInterop.SetupVoid("unregisterMenubarDocumentDismiss", _ => true).SetVoidResult();
        JSInterop.SetupVoid("registerNavigationMenuTriggerInteraction", _ => true).SetVoidResult();
        JSInterop.SetupVoid("unregisterNavigationMenuTriggerInteraction", _ => true).SetVoidResult();
        JSInterop.SetupVoid("registerRadioGroupItemKeys", _ => true).SetVoidResult();
        JSInterop.SetupVoid("unregisterRadioGroupItemKeys", _ => true).SetVoidResult();
        JSInterop.SetupVoid("registerSliderPointerBridge", _ => true).SetVoidResult();
        JSInterop.SetupVoid("unregisterSliderPointerBridge", _ => true).SetVoidResult();
        JSInterop.SetupVoid("syncInputValue", _ => true).SetVoidResult();
        JSInterop.SetupVoid("registerAssociatedFormReset", _ => true).SetVoidResult();
        JSInterop.SetupVoid("unregisterAssociatedFormReset", _ => true).SetVoidResult();
        JSInterop.SetupVoid("registerOneTimePasswordInput", _ => true).SetVoidResult();
        JSInterop.SetupVoid("unregisterOneTimePasswordInput", _ => true).SetVoidResult();
        JSInterop.SetupVoid("registerCheckboxRoot", _ => true).SetVoidResult();
        JSInterop.SetupVoid("unregisterCheckboxRoot", _ => true).SetVoidResult();
        JSInterop.SetupVoid("registerScrollAreaViewport", _ => true).SetVoidResult();
        JSInterop.SetupVoid("unregisterScrollAreaViewport", _ => true).SetVoidResult();
        JSInterop.SetupVoid("registerScrollAreaRoot", _ => true).SetVoidResult();
        JSInterop.SetupVoid("unregisterScrollAreaRoot", _ => true).SetVoidResult();
        JSInterop.SetupVoid("registerScrollAreaScrollbar", _ => true).SetVoidResult();
        JSInterop.SetupVoid("unregisterScrollAreaScrollbar", _ => true).SetVoidResult();
        JSInterop.SetupVoid("registerDismissableLayer", _ => true).SetVoidResult();
        JSInterop.SetupVoid("unregisterDismissableLayer", _ => true).SetVoidResult();
        JSInterop.SetupVoid("updateFocusScope", _ => true).SetVoidResult();
        JSInterop.SetupVoid("registerFocusScope", _ => true).SetVoidResult();
        JSInterop.SetupVoid("unregisterFocusScope", _ => true).SetVoidResult();
        JSInterop.SetupVoid("registerFocusGuards", _ => true).SetVoidResult();
        JSInterop.SetupVoid("unregisterFocusGuards", _ => true).SetVoidResult();
        JSInterop.SetupVoid("registerHideOthers", _ => true).SetVoidResult();
        JSInterop.SetupVoid("unregisterHideOthers", _ => true).SetVoidResult();
        JSInterop.SetupVoid("registerRemoveScroll", _ => true).SetVoidResult();
        JSInterop.SetupVoid("unregisterRemoveScroll", _ => true).SetVoidResult();
        JSInterop.SetupVoid("registerTooltipTrigger", _ => true).SetVoidResult();
        JSInterop.SetupVoid("unregisterTooltipTrigger", _ => true).SetVoidResult();
        JSInterop.SetupVoid("registerTooltipContent", _ => true).SetVoidResult();
        JSInterop.SetupVoid("unregisterTooltipContent", _ => true).SetVoidResult();
        JSInterop.SetupVoid("disableHoverCardContentTabNavigation", _ => true).SetVoidResult();
        JSInterop.SetupVoid("registerHoverCardSelectionContainment", _ => true).SetVoidResult();
        JSInterop.SetupVoid("unregisterHoverCardSelectionContainment", _ => true).SetVoidResult();
        JSInterop.SetupVoid("registerPopperContent", _ => true).SetVoidResult();
        JSInterop.SetupVoid("registerPopperContentBySelector", _ => true).SetVoidResult();
        JSInterop.SetupVoid("unregisterPopperContent", _ => true).SetVoidResult();
        JSInterop.SetupVoid("updatePopperContent", _ => true).SetVoidResult();
        JSInterop.SetupVoid("quarkDemo.scrollElementToTop", _ => true).SetVoidResult();
        JSInterop.Setup<string>("getTextContent", _ => true).SetResult(string.Empty);
        JSInterop.Setup<bool>("isFormControl", _ => true).SetResult(false);
        JSInterop.Setup<bool>("isDirectionRtl", _ => true).SetResult(false);
        JSInterop.Setup<bool>("isKeyboardInteractionMode", _ => true).SetResult(false);

        Services.AddMockJsRuntimeAsScoped();
        Services.AddBradixSuiteAsScoped();
        Services.AddDefaultQuarkOptionsAsScoped();
        Services.AddQuarkSidebarAsScoped();
        Services.AddQuarkChartScrollAsScoped();
        Services.AddQuarkCalendarAsScoped();
        var calendarModule = JSInterop.SetupModule("./_content/Soenneker.Quark.Suite/js/calendarinterop.js");
        calendarModule.SetupVoid("initialize", _ => true).SetVoidResult();
        calendarModule.SetupVoid("focus", _ => true).SetVoidResult();
        calendarModule.SetupVoid("destroy", _ => true).SetVoidResult();
        Services.AddScoped<Demo.Interops.Abstract.IDemoPageInterop, Demo.Interops.DemoPageInterop>();
        Services.AddKeyedSingleton<Func<Soenneker.Librarian.Browser.IBrowserLibrarianDatabase>>(typeof(Sidebar), () => new FakeSidebarLibrarianDatabase());
        Services.AddScoped<ILucideIconSvgProvider, FakeLucideIconSvgProvider>();
        Services.AddScoped<ISimpleIconsSvgProvider, FakeSimpleIconsSvgProvider>();
        Services.AddScoped<ICollapseCoordinator, CollapseCoordinator>();
        Services.AddScoped<ICollapseInterop, CollapseInterop>();
        Services.AddScoped<IScoreInterop, FakeScoreInterop>();
        Services.AddScoped<ISpinnerInterop, FakeSpinnerInterop>();
        Services.AddScoped<IScrollspyInterop, FakeScrollspyInterop>();
        Services.AddScoped<IThreadsInterop, FakeThreadsInterop>();
        Services.AddScoped<ISortableInterop, FakeSortableInterop>();
        Services.AddScoped<ICarouselInterop, FakeCarouselInterop>();
        Services.AddScoped<IInputInterop, FakeInputInterop>();
        Services.AddQuarkPaymentCardAsScoped();
        Services.AddQuarkFileDropZoneAsScoped();
        var fileDropModule = JSInterop.SetupModule("./_content/Soenneker.Quark.Suite/js/filedropinterop.js");
        fileDropModule.SetupVoid("register", _ => true).SetVoidResult();
        fileDropModule.SetupVoid("unregister", _ => true).SetVoidResult();
        Services.AddScoped<IPromptInputInterop, FakePromptInputInterop>();
        Services.AddScoped<INodeEditorInterop, FakeNodeEditorInterop>();
        Services.AddScoped<IResizableInterop, FakeResizableInterop>();
        Services.AddScoped<IOverlayInterop, FakeOverlayInterop>();
        Services.AddScoped<IThemeInterop, FakeThemeInterop>();
        Services.AddScoped<Demo.Services.ThemeService>();
        Services.AddScoped<ICodeEditorInterop, FakeCodeEditorInterop>();
        Services.AddScoped<ITablesInterop, FakeTablesInterop>();
        Services.AddScoped<IColorPickerInterop, FakeColorPickerInterop>();
        Services.AddScoped<IClipboardUtil, FakeClipboardUtil>();
        Services.AddScoped<ISonnerService, SonnerService>();
        Services.AddScoped<ISonnerInterop, FakeSonnerInterop>();
        Services.AddScoped<IC15tConsentService, FakeC15tConsentService>();
        Services.AddScoped<IQuarkDateTimeFormatter, QuarkDateTimeFormatter>();
        Services.AddScoped<IQuarkBrowserTimeZoneService, FakeBrowserTimeZoneService>();
    }

    private sealed class FakeLucideIconSvgProvider : ILucideIconSvgProvider
    {
        public string? GetSvg(string iconName)
        {
            return "<svg viewBox=\"0 0 24 24\" aria-hidden=\"true\"></svg>";
        }
    }

    private sealed class FakeSimpleIconsSvgProvider : ISimpleIconsSvgProvider
    {
        public string? GetSvg(string iconName)
        {
            return "<svg role=\"img\" viewBox=\"0 0 24 24\"><title>GitHub</title><path d=\"M1 1h22v22H1z\" /></svg>";
        }
    }

    private sealed class FakeScoreInterop : IScoreInterop
    {
        public ValueTask Initialize(CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeScrollspyInterop : IScrollspyInterop
    {
        public bool ProgressRegistered { get; private set; }

        public ValueTask RegisterScrollProgress(CancellationToken cancellationToken = default)
        {
            ProgressRegistered = true;
            return ValueTask.CompletedTask;
        }

        public bool? LastScrollSmooth { get; private set; }
        public ValueTask ScrollPageToTop(bool smooth, CancellationToken cancellationToken = default)
        {
            LastScrollSmooth = smooth;
            return ValueTask.CompletedTask;
        }

        public ValueTask Initialize(ElementReference element, ScrollspyInteropOptions options, DotNetObjectReference<Scrollspy> callbackReference,
            CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask Destroy(ElementReference element, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;
    }

    private sealed class FakeSortableInterop : ISortableInterop
    {
        public ValueTask Initialize(CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask InitializeList(ElementReference element, bool disabled, bool sort, int animation, bool forceFallback, string itemSelector, string? handleSelector,
            string? filterSelector, string? group, bool notifyOnReorder, DotNetObjectReference<SortableList> callbackReference,
            CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask Destroy(ElementReference element, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeThreadsInterop : IThreadsInterop
    {
        public ValueTask Initialize(CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask InitializeThread(ElementReference element, DotNetObjectReference<Thread> callbackReference, string initial, string resizeBehavior,
            bool stickToBottom, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask ScrollToBottom(ElementReference element, string behavior, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask Destroy(ElementReference element, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeThemeInterop : IThemeInterop
    {
        public bool IsDark { get; private set; }
        public ThemeMode Mode { get; private set; } = ThemeMode.System;
        public event Action<bool>? ThemeChanged;

        public ValueTask<bool> Initialize(CancellationToken cancellationToken = default) => ValueTask.FromResult(IsDark);

        public ValueTask<bool> Initialize(ThemeMode defaultMode, CancellationToken cancellationToken = default)
        {
            Mode = defaultMode;
            IsDark = defaultMode == ThemeMode.Dark;
            return ValueTask.FromResult(IsDark);
        }

        public ValueTask<bool> SetMode(ThemeMode mode, CancellationToken cancellationToken = default)
        {
            Mode = mode;
            IsDark = mode == ThemeMode.Dark;
            ThemeChanged?.Invoke(IsDark);
            return ValueTask.FromResult(IsDark);
        }

        public ValueTask<bool> Toggle(CancellationToken cancellationToken = default) =>
            SetMode(IsDark ? ThemeMode.Light : ThemeMode.Dark, cancellationToken);

        public ValueTask<bool> GetIsDark(CancellationToken cancellationToken = default) => ValueTask.FromResult(IsDark);

        public ValueTask<bool> UseSystem(CancellationToken cancellationToken = default) => SetMode(ThemeMode.System, cancellationToken);

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeOverlayInterop : IOverlayInterop
    {
        public ValueTask Initialize(CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask Activate(string overlayId, ElementReference container, bool trapFocus = true, bool lockScroll = true, string? initialFocusSelector = null,
            CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask ActivateScrollLock(string overlayId, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask Deactivate(string overlayId, bool unlockScroll = true, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask ReleaseScrollLocks(CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeCarouselInterop : ICarouselInterop
    {
        public ValueTask Initialize(ElementReference element, DotNetObjectReference<Carousel> callbackReference, int currentIndex, bool isVertical, string? align,
            CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask<double> MeasureOffset(ElementReference element, int currentIndex, bool isVertical, string? align,
            CancellationToken cancellationToken = default) => ValueTask.FromResult(0d);

        public ValueTask Destroy(ElementReference element, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakePromptInputInterop : IPromptInputInterop
    {
        public ValueTask RegisterTextarea(ElementReference textarea, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask UnregisterTextarea(ElementReference textarea, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask OpenFileDialogById(string inputId, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask RegisterAttachmentsById(string inputId, DotNetObjectReference<PromptInputActionAddAttachments> callbackReference, bool globalDrop,
            CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask UnregisterAttachmentsById(string inputId, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeInputInterop : IInputInterop
    {
        public InputSelectionSnapshot? Selection { get; set; }
        public ValueTask Initialize(CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask RegisterNavigationKeys(ElementReference element, string[] keys, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask RegisterTagInputKeys(ElementReference input, string[] delimiters, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask SubmitOtp(ElementReference input, string original, string sanitized, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask RegisterDigitMask(ElementReference input, string mask, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;
        public ValueTask RegisterComboboxKeys(ElementReference input, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask UnregisterComboboxKeys(ElementReference input, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask<InputSelectionSnapshot?> GetSelection(ElementReference input, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(Selection);

        public ValueTask RestoreSelection(ElementReference input, int start, int end, string? value, CancellationToken cancellationToken = default) =>
            ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeResizableInterop : IResizableInterop
    {
        public int RegisterHandleCallCount { get; private set; }

        public ValueTask Initialize(CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask RegisterHandle(ElementReference handle, ElementReference group, string orientation,
            DotNetObjectReference<ResizablePanelGroup> callbackReference, int handleIndex, CancellationToken cancellationToken = default)
        {
            RegisterHandleCallCount++;
            return ValueTask.CompletedTask;
        }

        public ValueTask UnregisterHandle(ElementReference handle, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask StartDrag(ElementReference group, long pointerId, double clientX, double clientY, string orientation,
            DotNetObjectReference<ResizablePanelGroup> callbackReference, int handleIndex, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask StopDrag(CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeCodeEditorInterop : ICodeEditorInterop
    {
        public ValueTask ObserveVisibility(ElementReference container, DotNetObjectReference<CodeEditor> receiver,
            CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask UnobserveVisibility(ElementReference container, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public List<(bool ReadOnly, bool WordWrap, bool Minimap, bool AutoHeight, int? MinLines, int? MaxLines, string? AriaLabel)> OptionUpdates { get; } = [];
        public int ThemeRegistrations { get; private set; }
        public int ThemeUnregistrations { get; private set; }

        public ValueTask UpdateOptions(ElementReference container, bool readOnly, bool wordWrap, bool minimap, bool autoHeight,
            int? minLines, int? maxLines, string? ariaLabel, CancellationToken cancellationToken = default)
        {
            OptionUpdates.Add((readOnly, wordWrap, minimap, autoHeight, minLines, maxLines, ariaLabel));
            return ValueTask.CompletedTask;
        }

        public ValueTask Initialize(CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask CreateEditor(ElementReference container, string optionsJson, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask SetValue(ElementReference container, string value, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask<string?> GetValue(ElementReference container, CancellationToken cancellationToken = default) => ValueTask.FromResult<string?>(string.Empty);

        public ValueTask SetLanguage(ElementReference container, string language, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask SetTheme(string theme, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask DisposeEditor(ElementReference container, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask Layout(ElementReference container, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask UpdateContentHeight(ElementReference container, int? minLines = null, int? maxLines = null, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask AddContentChangeListener(ElementReference container, int? minLines = null, int? maxLines = null, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask RegisterContentChangedCallback(ElementReference container, DotNetObjectReference<CodeEditor> dotNetRef,
            CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask ConfigureFileDrop(ElementReference container, ElementReference dropZone, string inputId,
            CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask RemoveFileDrop(ElementReference container, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask InsertTextAtDropPosition(ElementReference container, string text,
            CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask RegisterThemeChangedCallback(DotNetObjectReference<CodeEditor> dotNetRef, CancellationToken cancellationToken = default)
        {
            ThemeRegistrations++;
            return ValueTask.CompletedTask;
        }

        public ValueTask UnregisterThemeChangedCallback(DotNetObjectReference<CodeEditor> dotNetRef)
        {
            ThemeUnregistrations++;
            return ValueTask.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeTablesInterop : ITablesInterop
    {
        public ValueTask Initialize(CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask StartAdaptiveLayout(ElementReference element, ElementReference columns, TableColumnSizingOptions options, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask StopAdaptiveLayout(ElementReference element, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeColorPickerInterop : IColorPickerInterop
    {
        public ValueTask<string?> PickColor(CancellationToken cancellationToken = default) => ValueTask.FromResult<string?>(null);

        public ValueTask<bool> RegisterCanvas(ElementReference canvas, DotNetObjectReference<ColorPicker> callbackReference, bool disabled,
            CancellationToken cancellationToken = default) => ValueTask.FromResult(true);

        public ValueTask UnregisterCanvas(ElementReference canvas, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeSpinnerInterop : ISpinnerInterop
    {
        public ValueTask Initialize(CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeNodeEditorInterop : INodeEditorInterop
    {
        public ValueTask<Dictionary<string, double[]>> LoadLayout(string key, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(new Dictionary<string, double[]>());

        public ValueTask SaveLayout(string key, NodeEditorNodePositionChangedEventArgs[] changes, CancellationToken cancellationToken = default) =>
            ValueTask.CompletedTask;

        public ValueTask Initialize(string id, NodeEditorOptions options, DotNetObjectReference<NodeEditor> callbackReference,
            CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask Refresh(string id, NodeEditorOptions options, string? selectedNodeId, IReadOnlyList<string> selectedNodeIds, string? selectedEdgeId,
            CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask ZoomBy(string id, double delta, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask FitView(string id, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask ResetView(string id, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask<NodeEditorGraphPoint> ClientToGraph(string id, double clientX, double clientY, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(new NodeEditorGraphPoint { X = clientX, Y = clientY });

        public ValueTask Destroy(string id, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeClipboardUtil : IClipboardUtil
    {
        public ValueTask<bool> HasClipboard(CancellationToken cancellationToken = default) => ValueTask.FromResult(true);

        public ValueTask<ClipboardPermissionState> GetReadPermissionState(CancellationToken cancellationToken = default)
            => ValueTask.FromResult(ClipboardPermissionState.Granted);

        public ValueTask<ClipboardPermissionState> GetWritePermissionState(CancellationToken cancellationToken = default)
            => ValueTask.FromResult(ClipboardPermissionState.Granted);

        public ValueTask<string> ReadText(CancellationToken cancellationToken = default) => ValueTask.FromResult(string.Empty);

        public ValueTask<(bool Success, string? Text)> TryReadText(CancellationToken cancellationToken = default)
            => ValueTask.FromResult((true, (string?) string.Empty));

        public ValueTask WriteText(string? text, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask<bool> TryWriteText(string? text, CancellationToken cancellationToken = default) => ValueTask.FromResult(true);

        public ValueTask CopyText(string? text, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask CopyPlainAndHtml(string plainText, string? html = null, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask<IReadOnlyList<ClipboardItemDto>> Read(CancellationToken cancellationToken = default)
            => ValueTask.FromResult<IReadOnlyList<ClipboardItemDto>>(Array.Empty<ClipboardItemDto>());

        public ValueTask Write(IEnumerable<ClipboardItemDto> items, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask Clear(CancellationToken cancellationToken = default) => ValueTask.CompletedTask;
    }

    private sealed class FakeSonnerInterop : ISonnerInterop
    {
        public ValueTask Initialize(CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask RegisterHotkey(ElementReference section, IReadOnlyList<string>? hotkey, CancellationToken cancellationToken = default)
            => ValueTask.CompletedTask;

        public ValueTask UnregisterHotkey(ElementReference section, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask<bool> RegisterSwipeHandlers(ElementReference section, DotNetObjectReference<Sonner> callbackReference,
            CancellationToken cancellationToken = default)
            => ValueTask.FromResult(true);

        public ValueTask UnregisterSwipeHandlers(ElementReference section, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask<Dictionary<string, double>> MeasureToastHeights(ElementReference section, CancellationToken cancellationToken = default)
            => ValueTask.FromResult(new Dictionary<string, double>());

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeC15tConsentService : IC15tConsentService
    {
        public C15tConsentState CurrentState { get; private set; } = new();

        public bool HasConsent(string category) =>
            CurrentState.Consents?.TryGetValue(category, out var value) == true && value;

        public ValueTask<C15tConsentState?> Initialize(C15tOptions? options = null, CancellationToken cancellationToken = default) =>
            CurrentStateResult();

        public ValueTask<C15tConsentState?> Refresh(CancellationToken cancellationToken = default) =>
            CurrentStateResult();

        public ValueTask<C15tConsentState?> AcceptAll(CancellationToken cancellationToken = default) =>
            CurrentStateResult();

        public ValueTask<C15tConsentState?> RejectNonNecessary(CancellationToken cancellationToken = default) =>
            CurrentStateResult();

        public ValueTask<C15tConsentState?> SaveCustom(CancellationToken cancellationToken = default) =>
            CurrentStateResult();

        public ValueTask<C15tConsentState?> SetConsent(string category, bool value, CancellationToken cancellationToken = default)
        {
            CurrentState.Consents ??= [];
            CurrentState.Consents[category] = value;
            return CurrentStateResult();
        }

        public ValueTask<C15tConsentState?> SetSelectedConsent(string category, bool value, CancellationToken cancellationToken = default)
        {
            CurrentState.SelectedConsents ??= [];
            CurrentState.SelectedConsents[category] = value;
            return CurrentStateResult();
        }

        public ValueTask<C15tConsentState?> OpenDialog(CancellationToken cancellationToken = default)
        {
            CurrentState.IsPrivacyDialogOpen = true;
            return CurrentStateResult();
        }

        public ValueTask<C15tConsentState?> ShowBanner(CancellationToken cancellationToken = default)
        {
            CurrentState.ShowPopup = true;
            return CurrentStateResult();
        }

        public ValueTask<C15tConsentState?> CloseUi(CancellationToken cancellationToken = default)
        {
            CurrentState.ShowPopup = false;
            CurrentState.IsPrivacyDialogOpen = false;
            return CurrentStateResult();
        }

        public ValueTask<C15tConsentState?> ResetConsents(CancellationToken cancellationToken = default)
        {
            CurrentState = new C15tConsentState();
            return CurrentStateResult();
        }

        private ValueTask<C15tConsentState?> CurrentStateResult() =>
            ValueTask.FromResult<C15tConsentState?>(CurrentState);
    }

    private sealed class FakeBrowserTimeZoneService : IQuarkBrowserTimeZoneService
    {
        public ValueTask<string?> GetTimeZoneId(CancellationToken cancellationToken = default) => ValueTask.FromResult<string?>("UTC");
    }

}

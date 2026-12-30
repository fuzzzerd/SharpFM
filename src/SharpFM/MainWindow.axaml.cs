using System;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using AvaloniaEdit;
using AvaloniaEdit.Editing;
using SharpFM.Diagnostics;
using SharpFM.Dialogs;
using SharpFM.Editors;
using SharpFM.Plugin;
using SharpFM.Plugin.UI;
using SharpFM.PluginManager;
using SharpFM.Services;
using SharpFM.ViewModels;

namespace SharpFM;

[ExcludeFromCodeCoverage]
public partial class MainWindow : Window
{
    private PluginService? _pluginService;
    private PluginUIHost? _pluginHost;
    private PluginConfigService? _pluginConfigService;
    private SessionStateService? _sessionService;

    public MainWindow()
    {
        InitializeComponent();

        problemsPanelBorder.PropertyChanged += (_, change) =>
        {
            if (change.Property != IsVisibleProperty) return;
            var row = workspaceGrid.RowDefinitions[3];
            row.MinHeight = problemsPanelBorder.IsVisible ? 110 : 0;
            row.MaxHeight = problemsPanelBorder.IsVisible ? double.PositiveInfinity : 0;
        };

        // "Manage Plugins..." menu item
        var managePlugins = this.FindControl<MenuItem>("managePluginsMenuItem");
        if (managePlugins != null)
            managePlugins.Click += (_, _) => ShowPluginManager();

        // "FileMaker Clipboard Diagnostics..." menu item
        var rawClipboard = this.FindControl<MenuItem>("rawClipboardMenuItem");
        if (rawClipboard != null)
            rawClipboard.Click += (_, _) => new RawClipboardWindow().Show(this);

        // "About SharpFM..." menu item
        var about = this.FindControl<MenuItem>("aboutMenuItem");
        if (about != null)
            about.Click += (_, _) => ShowAbout();

        // Tunnel-phase Ctrl+V — see OnPreviewKeyDown.
        AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);

        // Wire up plugin UI when DataContext is set
        DataContextChanged += OnDataContextChanged;

        // Persist open tabs on close so the next launch can restore them.
        Closing += (_, _) =>
        {
            if (_sessionService is not null && DataContext is MainWindowViewModel vm)
                _sessionService.Save(vm.CaptureSessionState());
        };
    }

    public void SetSessionService(SessionStateService sessionService) =>
        _sessionService = sessionService;

    public void SetPluginServices(PluginService pluginService, PluginUIHost pluginHost, PluginConfigService pluginConfigService)
    {
        _pluginService = pluginService;
        _pluginHost = pluginHost;
        _pluginConfigService = pluginConfigService;
    }

    private void OnProblemSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is not ListBox { SelectedItem: ProblemRow { Line: int line, Column: int column } } ||
            DataContext is not MainWindowViewModel { SelectedClip: { Editor: FallbackXmlEditor editor } clip })
            return;

        if (!editor.CanNavigateTo(clip.Clip.Xml, line, column) || clip.EditorView is not TextEditor view)
            return;

        view.CaretOffset = editor.Document.GetOffset(line, column);
        view.ScrollTo(line, column);
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;

        BuildPluginMenuItems(vm);

        if (vm.PluginUI is { } pluginUI)
            pluginUI.PropertyChanged += OnPluginUIPropertyChanged;
    }

    private void OnPluginUIPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PluginUIHost.IsVisible))
            UpdatePluginPanelVisibility();
        else if (e.PropertyName == nameof(PluginUIHost.PanelControl))
            UpdatePluginPanelContent();
    }

    private void BuildPluginMenuItems(MainWindowViewModel vm)
    {
        var pluginsMenu = this.FindControl<MenuItem>("pluginsMenu");
        var manageItem = this.FindControl<MenuItem>("managePluginsMenuItem");
        var pluginUI = vm.PluginUI;
        if (pluginsMenu is null || manageItem is null || vm.AllPlugins.Count == 0)
        {
            RegisterPluginKeyBindings(vm);
            return;
        }

        var insertIndex = pluginsMenu.Items.IndexOf(manageItem);

        foreach (var plugin in vm.AllPlugins)
        {
            var isPanel = pluginUI?.HasPanel(plugin) ?? false;
            var hasActions = plugin.MenuActions.Count > 0;

            if (!isPanel && !hasActions) continue;

            MenuItem pluginItem;

            if (isPanel && !hasActions)
            {
                // Panel with no custom actions — flat item that toggles the panel
                pluginItem = new MenuItem { Header = plugin.DisplayName, Tag = plugin };
                if (plugin.KeyBindings.Count > 0)
                    pluginItem.InputGesture = KeyGesture.Parse(plugin.KeyBindings[0].Gesture);
                var p = plugin;
                pluginItem.Click += (_, _) => pluginUI?.TogglePanel(p);
            }
            else
            {
                // Submenu with actions (and toggle item for panels)
                pluginItem = new MenuItem { Header = plugin.DisplayName };

                if (isPanel)
                {
                    var toggleItem = new MenuItem { Header = "Toggle Panel" };
                    if (plugin.KeyBindings.Count > 0)
                        toggleItem.InputGesture = KeyGesture.Parse(plugin.KeyBindings[0].Gesture);
                    var p = plugin;
                    toggleItem.Click += (_, _) => pluginUI?.TogglePanel(p);
                    pluginItem.Items.Add(toggleItem);
                }

                foreach (var action in plugin.MenuActions)
                {
                    var actionItem = new MenuItem { Header = action.Label };
                    if (action.Gesture is not null)
                        actionItem.InputGesture = KeyGesture.Parse(action.Gesture);
                    var cb = action.Callback;
                    actionItem.Click += (_, _) => cb();
                    pluginItem.Items.Add(actionItem);
                }
            }

            pluginsMenu.Items.Insert(insertIndex++, pluginItem);
        }

        pluginsMenu.Items.Insert(insertIndex, new Separator());
        RegisterPluginKeyBindings(vm);
    }

    private void RegisterPluginKeyBindings(MainWindowViewModel vm)
    {
        var pluginUI = vm.PluginUI;

        foreach (var plugin in vm.AllPlugins)
        {
            foreach (var binding in plugin.KeyBindings)
            {
                var gesture = KeyGesture.Parse(binding.Gesture);
                var p = plugin;
                var cb = binding.Callback;

                KeyBindings.Add(new KeyBinding
                {
                    Gesture = gesture,
                    Command = new PluginKeyCommand(() =>
                    {
                        if (pluginUI?.HasPanel(p) == true)
                            pluginUI.TogglePanel(p);
                        cb();
                    })
                });
            }
        }
    }

    /// <summary>
    /// Simple ICommand wrapper for plugin key binding callbacks.
    /// </summary>
    private class PluginKeyCommand(Action callback) : System.Windows.Input.ICommand
    {
#pragma warning disable CS0067 // Required by ICommand interface
        public event EventHandler? CanExecuteChanged;
#pragma warning restore CS0067
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => callback();
    }

    private void UpdatePluginPanelVisibility()
    {
        if (DataContext is not MainWindowViewModel vm) return;

        var visible = vm.PluginUI?.IsVisible ?? false;
        pluginSplitter.IsVisible = visible;
        pluginPanelBorder.IsVisible = visible;
        editorPluginGrid.ColumnDefinitions[1].Width = visible ? new GridLength(16) : new GridLength(0);
        editorPluginGrid.ColumnDefinitions[2].Width = visible ? new GridLength(350) : new GridLength(0);
    }

    private void UpdatePluginPanelContent()
    {
        if (DataContext is not MainWindowViewModel vm) return;

        var host = this.FindControl<ContentControl>("pluginPanelHost");
        if (host is not null)
            host.Content = vm.PluginUI?.PanelControl;
    }

    private void ShowPluginManager()
    {
        if (_pluginService is null || _pluginHost is null || _pluginConfigService is null) return;
        if (DataContext is not MainWindowViewModel vm) return;

        var window = new PluginManagerWindow();
        window.Configure(_pluginService, _pluginHost, vm, _pluginConfigService);
        window.ShowDialog(this);
    }

    // Shared across About-dialog opens so we don't churn sockets. The dialog
    // can't open often enough for the static lifetime to matter; this just
    // keeps GitHub's per-IP rate-limit accounting consistent across opens.
    private static readonly System.Net.Http.HttpClient AboutHttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(10),
    };

    private void ShowAbout()
    {
        if (DataContext is not MainWindowViewModel vm) return;

        var hostChecker = new HostUpdateCheck(AboutHttpClient, MainWindowViewModel.Version);
        var aboutVm = new AboutViewModel(
            "SharpFM",
            MainWindowViewModel.Version,
            hostChecker,
            new Uri("https://github.com/fuzzzerd/SharpFM"),
            vm.AllPlugins);

        var dialog = new AboutDialog();
        dialog.Configure(aboutVm);
        dialog.ShowDialog(this);
    }

    // --- Tree / tab interaction ---

    // Walk the visual tree up from the tapped item to find the clip node that
    // was hit. TreeView raises Tapped with e.Source pointing at the innermost
    // text/border; we need the DataContext of the enclosing TreeViewItem.
    private static ClipTreeNodeViewModel? FindClipNode(object? source)
    {
        var current = source as Control;
        while (current is not null)
        {
            if (current is TreeViewItem tvi && tvi.DataContext is ClipTreeNodeViewModel node)
                return node;
            if (current.DataContext is ClipTreeNodeViewModel d)
                return d;
            current = current.Parent as Control;
        }
        return null;
    }

    private void ClipsTree_Tapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;
        var node = FindClipNode(e.Source);
        if (node is null) return;
        if (node.Clip is not null)
        {
            vm.OpenClipAsPreview(node.Clip);
            return;
        }
        vm.OpenFolderAsSelection(node.Path);
    }

    // Right-click bypasses the Tapped handler, so the context menu would
    // otherwise operate on whatever was previously selected. Promote the
    // right-clicked node into the active selection before the menu opens —
    // and treat a click in the empty area as "select the repository root".
    private void ClipsTree_ContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;
        var node = FindClipNode(e.Source);
        if (node is null)
        {
            vm.OpenFolderAsSelection([]);
            return;
        }
        if (node.Clip is not null)
        {
            vm.OpenClipAsPreview(node.Clip);
            return;
        }
        vm.OpenFolderAsSelection(node.Path);
    }

    private void ClipsTree_DoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;
        var node = FindClipNode(e.Source);
        if (node?.Clip is null) return;
        vm.OpenClipAsPermanent(node.Clip);
    }

    private void TabHeader_DoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;
        if ((sender as Control)?.DataContext is OpenTabViewModel tab)
            vm.OpenTabs.Graduate(tab);
    }

    private void CloseTab_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;
        if ((sender as Button)?.Tag is OpenTabViewModel tab)
            vm.OpenTabs.Close(tab);
    }

    // Ctrl+V dispatch (issue #197). A Window-level KeyBinding fires before
    // the focused control sees the keystroke, which broke plain-text paste
    // in the script editor and the search box. Bubble-phase OnKeyDown does
    // the opposite — text editors mark Ctrl+V handled, so the Window never
    // sees the global case. Tunnel-phase preview lets us inspect the key
    // first and decide based on focus: hand off to text editors, otherwise
    // intercept for the FileMaker-clip paste.
    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.V) return;
        if (e.KeyModifiers != KeyModifiers.Control) return;
        if (IsTextInputFocused()) return;
        if (DataContext is not MainWindowViewModel vm) return;

        e.Handled = true;
        _ = vm.PasteFileMakerClipData();
    }

    private bool IsTextInputFocused()
    {
        var focused = FocusManager?.GetFocusedElement() as Visual;
        while (focused is not null)
        {
            if (focused is TextBox or TextEditor or TextArea)
                return true;
            focused = focused.GetVisualParent();
        }
        return false;
    }
}

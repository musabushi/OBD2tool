using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using AudiAI.App.ViewModels;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.Input;

namespace AudiAI.App.Controls;

/// <summary>
/// Interactive ECU topology visualization showing discovered and catalogue ECUs with
/// logical/physical address distinction and verification states.
/// </summary>
public partial class EcuTopologyControl : UserControl
{
    public static readonly DependencyProperty NodesProperty = DependencyProperty.Register(
        nameof(Nodes),
        typeof(ObservableCollection<EcuTopologyNodeViewModel>),
        typeof(EcuTopologyControl),
        new PropertyMetadata(null, OnNodesChanged));

    public static readonly DependencyProperty SelectedNodeProperty = DependencyProperty.Register(
        nameof(SelectedNode),
        typeof(EcuTopologyNodeViewModel),
        typeof(EcuTopologyControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSelectedNodeChanged));

    public static readonly DependencyProperty SelectedFilterProperty = DependencyProperty.Register(
        nameof(SelectedFilter),
        typeof(EcuTopologyFilter),
        typeof(EcuTopologyControl),
        new PropertyMetadata(EcuTopologyFilter.All, OnFilterChanged));

    public static readonly DependencyProperty HasNodesProperty = DependencyProperty.Register(
        nameof(HasNodes),
        typeof(bool),
        typeof(EcuTopologyControl),
        new PropertyMetadata(false));

    public ObservableCollection<EcuTopologyNodeViewModel> Nodes
    {
        get => (ObservableCollection<EcuTopologyNodeViewModel>)GetValue(NodesProperty);
        set => SetValue(NodesProperty, value);
    }

    public EcuTopologyNodeViewModel? SelectedNode
    {
        get => (EcuTopologyNodeViewModel?)GetValue(SelectedNodeProperty);
        set => SetValue(SelectedNodeProperty, value);
    }

    public EcuTopologyFilter SelectedFilter
    {
        get => (EcuTopologyFilter)GetValue(SelectedFilterProperty);
        set => SetValue(SelectedFilterProperty, value);
    }

    public bool HasNodes
    {
        get => (bool)GetValue(HasNodesProperty);
        private set => SetValue(HasNodesProperty, value);
    }

    public EcuTopologyFilter[] FilterOptions { get; } =
    [
        EcuTopologyFilter.All,
        EcuTopologyFilter.CatalogueOnly,
        EcuTopologyFilter.Discovered,
        EcuTopologyFilter.Verified,
        EcuTopologyFilter.WithFaults
    ];

    public ObservableCollection<EcuTopologyNodeViewModel> FilteredNodes { get; } = [];

    public IRelayCommand<EcuTopologyNodeViewModel> SelectNodeCommand { get; }

    public EcuTopologyControl()
    {
        SetCurrentValue(NodesProperty, new ObservableCollection<EcuTopologyNodeViewModel>());
        InitializeComponent();
        SelectNodeCommand = new RelayCommand<EcuTopologyNodeViewModel>(SelectNode);
    }

    private void SelectNode(EcuTopologyNodeViewModel? node)
    {
        if (node is null)
            return;

        foreach (var n in Nodes)
        {
            n.IsSelected = false;
        }

        node.IsSelected = true;
        SetCurrentValue(SelectedNodeProperty, node);
    }

    private static void OnNodesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is EcuTopologyControl control)
        {
            if (e.OldValue is INotifyCollectionChanged oldNodes)
                CollectionChangedEventManager.RemoveHandler(oldNodes, control.NodesChanged);
            if (e.NewValue is INotifyCollectionChanged newNodes)
                CollectionChangedEventManager.AddHandler(newNodes, control.NodesChanged);
            control.RefreshFilteredNodes();
        }
    }

    private static void OnSelectedNodeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is EcuTopologyControl control && e.NewValue is EcuTopologyNodeViewModel node)
        {
            foreach (var n in control.Nodes)
            {
                n.IsSelected = ReferenceEquals(n, node);
            }
        }
    }

    private static void OnFilterChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is EcuTopologyControl control)
        {
            control.RefreshFilteredNodes();
        }
    }

    private void NodesChanged(object? sender, NotifyCollectionChangedEventArgs args) => RefreshFilteredNodes();

    private void RefreshFilteredNodes()
    {
        FilteredNodes.Clear();

        IEnumerable<EcuTopologyNodeViewModel> filtered = Nodes ?? [];

        filtered = SelectedFilter switch
        {
            EcuTopologyFilter.All => filtered,
            EcuTopologyFilter.CatalogueOnly => filtered.Where(n => n.VerificationState == EcuVerificationState.CatalogueExpected),
            EcuTopologyFilter.Discovered => filtered.Where(n => n.VerificationState == EcuVerificationState.Discovered),
            EcuTopologyFilter.Verified => filtered.Where(n => n.VerificationState == EcuVerificationState.Verified),
            EcuTopologyFilter.WithFaults => filtered.Where(n => n.HasFaultCount && n.FaultCount > 0),
            _ => filtered
        };

        foreach (var node in filtered)
        {
            FilteredNodes.Add(node);
        }

        HasNodes = FilteredNodes.Count > 0;
        SetCurrentValue(SelectedNodeProperty, FilteredNodes.FirstOrDefault());
    }
}

/// <summary>Filter options for the ECU topology view.</summary>
public enum EcuTopologyFilter
{
    All,
    CatalogueOnly,
    Discovered,
    Verified,
    WithFaults
}

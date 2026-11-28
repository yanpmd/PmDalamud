using System;
using System.Collections.Generic;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Classes;
using KamiToolKit.Nodes;
using Lumina.Text.ReadOnly;
using KamiToolKit.Enums;

namespace AetherBags.Nodes.Configuration.Category;

public sealed class StringListEditorNode : VerticalListNode
{
    private const float LabelWidth = 300f;
    private const float RowHeight = 28f;

    private List<string> _list = [];

    private readonly LabelTextNode _headerLabel;
    private readonly VerticalListNode _itemsContainer;
    private readonly TextInputNode _addInput;

    public Action? OnChanged { get; set; }

    public required ReadOnlySeString Label
    {
        get => _headerLabel.String;
        init => _headerLabel.String = value;
    }

    public StringListEditorNode()
    {
        FitContents = true;
        ItemSpacing = 4.0f;

        _headerLabel = new LabelTextNode
        {
            TextFlags = TextFlags.AutoAdjustNodeSize,
            Size = new Vector2(280, 18),
            TextColor = ColorHelper.GetColor(8),
        };
        AddNode(_headerLabel);

        _itemsContainer = new VerticalListNode
        {
            Size = new Vector2(LabelWidth + 40f, 0),
            ItemSpacing = 2.0f,
            FitContents = true,
            FirstItemSpacing = 2,
        };
        AddNode(_itemsContainer);

        var addRow = new HorizontalListNode
        {
            Size = new Vector2(LabelWidth + 40f, RowHeight),
            ItemSpacing = 4.0f,
        };

        _addInput = new TextInputNode
        {
            Size = new Vector2(200, RowHeight),
            PlaceholderString = Localization.Get("ListEditor.AddNew"),
            OnInputComplete = _ => AddCurrentValue(),
        };
        addRow.AddNode(_addInput);

        var addButton = new TextButtonNode
        {
            Size = new Vector2(60, RowHeight),
            String = Localization.Get("Common.Add"),
            OnClick = AddCurrentValue,
        };
        addRow.AddNode(addButton);

        AddNode(addRow);
    }

    public void SetList(List<string> newList)
    {
        _list = newList;
        RefreshItems();
    }

    private void AddCurrentValue()
    {
        var value = _addInput.String.ExtractText();
        if (!string.IsNullOrWhiteSpace(value) && !_list.Contains(value))
        {
            _list.Add(value);
            _addInput.String = "";
            RefreshItemsDeferred();
        }
    }

    private void RefreshItemsDeferred()
    {
        // Input-complete and click callbacks run inside the game's event dispatch;
        // disposing the row components there lets the current event reach a freed node.
        Services.Framework.RunOnTick(() =>
        {
            RefreshItems();
            OnChanged?.Invoke();
        }, delayTicks: 2);
    }

    private unsafe void RefreshItems()
    {
        _itemsContainer.Clear();

        foreach (var value in _list)
        {
            _itemsContainer.AddNode(CreateItemNode(value));
        }

        if (_list.Count == 0)
        {
            _itemsContainer.Height = 0;
        }

        _itemsContainer.RecalculateLayout();
        RecalculateLayout();

        // Drop disposed nodes from the addon's collision list to avoid use-after-free in input handling.
        var addon = RaptureAtkUnitManager.Instance()->GetAddonByNode(this);
        if (addon is not null)
            addon->UpdateCollisionNodeList(false);
    }

    private StringListItemNode CreateItemNode(string value) => new(value)
    {
        Size = new Vector2(LabelWidth + 40f, RowHeight),
        OnRemove = () => RemoveValue(value),
    };

    private void RemoveValue(string value)
    {
        _list.Remove(value);
        RefreshItemsDeferred();
    }
}

public sealed class StringListItemNode : HorizontalListNode
{
    private const float LabelWidth = 300f;

    public string Value { get; }
    public Action? OnRemove { get; init; }

    public StringListItemNode(string value)
    {
        Value = value;
        ItemSpacing = 4.0f;

        AddNode(new LabelTextNode
        {
            Size = new Vector2(LabelWidth, 24),
            String = value,
            TextColor = ColorHelper.GetColor(3),
        });

        AddNode(new CircleButtonNode
        {
            Size = new Vector2(28, 28),
            Icon = CircleButtonIcon.Cross,
            OnClick = () => OnRemove?.Invoke(),
        });
    }
}
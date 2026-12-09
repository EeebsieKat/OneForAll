using Godot;

[GlobalClass]
public partial class PassiveSlot : PanelContainer
{
	private Item _item;
	private TextureRect _textureRect;
	private Label _nameLabel;
	private Label _levelLabel;

	[Export]
	public Item Item
	{
		get => _item;
		set
		{
			_item = value;
			UpdateLabels();

			if (_textureRect != null)
			{
				_textureRect.Texture = _item?.Icon;
			}

			if (_item is PassiveItem passiveItem && Owner is Node3D player)
			{
				passiveItem.PlayerReference = player;
			}
		}
	}

	public override void _Ready()
	{
		ClipContents = false;

		_textureRect = GetNodeOrNull<TextureRect>("IconSlot");
		EnsureLabels();
		UpdateLabels();

		if (_textureRect != null && _item != null)
		{
			_textureRect.Texture = _item.Icon;
		}

		if (_item is PassiveItem passiveItem && Owner is Node3D player)
		{
			passiveItem.PlayerReference = player;
		}
	}

	private void EnsureLabels()
	{
		_nameLabel = GetNodeOrNull<Label>("%NameLabel") ?? GetNodeOrNull<Label>("NameLabel");
		if (_nameLabel == null)
		{
			_nameLabel = new Label
			{
				Name = "NameLabel",
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Top,
				MouseFilter = MouseFilterEnum.Ignore,
				AutowrapMode = TextServer.AutowrapMode.Off,
				ClipText = false
			};
			_nameLabel.AddThemeFontSizeOverride("font_size", 12);
			AddChild(_nameLabel);
		}

		_levelLabel = GetNodeOrNull<Label>("%LevelLabel") ?? GetNodeOrNull<Label>("LevelLabel");
		if (_levelLabel == null)
		{
			_levelLabel = new Label
			{
				Name = "LevelLabel",
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Top,
				MouseFilter = MouseFilterEnum.Ignore,
				AutowrapMode = TextServer.AutowrapMode.Off,
				ClipText = false
			};
			_levelLabel.AddThemeFontSizeOverride("font_size", 11);
			AddChild(_levelLabel);
		}

		Resized += PositionLabels;
		PositionLabels();
	}

	private void PositionLabels()
    {
        if (!IsInsideTree())
            return;

        float nextY = Size.Y + 2f;

        if (_nameLabel != null && _nameLabel.GetParent() == this)
        {
            _nameLabel.SetAnchorsPreset(LayoutPreset.TopLeft);
            _nameLabel.Position = new Vector2((Size.X - _nameLabel.Size.X) * 0.5f, nextY);

            if (_nameLabel.Visible)
            {
                float titleHeight = Mathf.Max(_nameLabel.Size.Y, _nameLabel.GetMinimumSize().Y);
                nextY = _nameLabel.Position.Y + titleHeight + 20f;
            }
        }

        if (_levelLabel != null && _levelLabel.GetParent() == this)
        {
            _levelLabel.SetAnchorsPreset(LayoutPreset.TopLeft);
            _levelLabel.Position = new Vector2((Size.X - _levelLabel.Size.X) * 0.5f, nextY);
        }
    }

	private void UpdateLabels()
	{
		if (_nameLabel != null)
		{
			string title = _item?.Title;
			_nameLabel.Text = title ?? string.Empty;
			_nameLabel.Visible = !string.IsNullOrEmpty(title);
			_nameLabel.ResetSize();
		}

		if (_levelLabel != null)
		{
			if (_item == null)
			{
				_levelLabel.Text = string.Empty;
				_levelLabel.Visible = false;
			}
			else
			{
				int level = GetItemLevel(_item);
				_levelLabel.Text = $"Lv. {level}";
				_levelLabel.Visible = true;
			}
			_levelLabel.ResetSize();
		}

		PositionLabels();
	}

	private static int GetItemLevel(Item item)
	{
		if (item == null)
			return 1;

		var prop = item.GetType().GetProperty("Level") ?? item.GetType().GetProperty("CurrentLevel");
		if (prop != null && prop.PropertyType == typeof(int))
		{
			return Mathf.Max(1, (int)prop.GetValue(item));
		}

		return 1;
	}
}
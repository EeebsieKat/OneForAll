using Godot;
using Godot.Collections;
using System.Collections.Generic;

public partial class Chest : NinePatchRect
{
	[Export] public AudioStream OpenSound;
	[Export] public float NewItemChance = 0.35f;
	[Export] public Array<Weapon> UnlockableWeapons = new();
	[Export] public Array<PassiveItem> UnlockablePassives = new();

	private AnimatedSprite2D _chest;
	private Button _openButton;
	private Button _closeButton;
	private Options _options;
	private Control _rewards;

	private readonly RandomNumberGenerator _rng = new();
	private bool _grantedNewWeaponThisChest = false;
	private bool _grantedNewPassiveThisChest = false;

	public override void _Ready()
	{
		_rng.Randomize();

		ProcessMode = ProcessModeEnum.Always;

		_chest = GetNodeOrNull<AnimatedSprite2D>("AnimatedSprite2D");
		_openButton = GetNodeOrNull<Button>("Open");
		_closeButton = GetNodeOrNull<Button>("Close");
		_options = GetNodeOrNull<Options>("%Options");
		_rewards = GetNodeOrNull<Control>("Rewards");

		if (_chest != null)
			_chest.ProcessMode = ProcessModeEnum.Always;

		Hide();
		if (_openButton != null) _openButton.Show();
		if (_closeButton != null) _closeButton.Hide();
	}

	public void Open()
	{
		ClearReward();
		if (_chest != null)
		{
			_chest.Visible = true;
			_chest.Play("idle_boss_chest");
		}
		GetTree().Paused = true;
		Show();
		if (_openButton != null) _openButton.Show();
		if (_closeButton != null) _closeButton.Hide();
	}

	public async void _on_open_pressed()
	{
		if (_openButton != null)
			_openButton.Disabled = true;

		SoundManagert.Instance?.PlaySfx(OpenSound);

		if (_chest != null)
		{
			_chest.Play("open_boss_chest");
			await ToSignal(_chest, AnimatedSprite2D.SignalName.AnimationFinished);
		}

		if (_openButton != null)
		{
			_openButton.Hide();
			_openButton.Disabled = false;
		}
		if (_closeButton != null) _closeButton.Show();

		SetReward();
	}

	public void _on_close_pressed()
	{
		Hide();
		GetTree().Paused = false;
	}

	private void SetReward()
	{
		ClearReward();
		_grantedNewWeaponThisChest = false;
		_grantedNewPassiveThisChest = false;

		float chance = _rng.Randf();
		if (chance < 0.5f)
		{
			UpgradeItem(2, 3);
			GD.Print("rare");
		}
		else if (chance < 0.75f)
		{
			UpgradeItem(1, 4);
			GD.Print("epic");
		}
		else
		{
			UpgradeItem(0, 5);
			GD.Print("legendary");
		}
	}

	private static TextureRect FindSlotTextureRect(Node slot)
	{
		if (slot is TextureRect directTexRect)
			return directTexRect;

		foreach (Node child in slot.GetChildren())
		{
			if (child is TextureRect childTexRect)
				return childTexRect;
		}

		return null;
	}

	private static SubViewportContainer FindSlotViewportContainer(Node slot)
	{
		if (slot is SubViewportContainer directContainer)
			return directContainer;

		foreach (Node child in slot.GetChildren())
		{
			if (child is SubViewportContainer childContainer)
				return childContainer;
		}

		return null;
	}

	private void SetRewardSlotTexture(int index, Texture2D icon)
	{
		if (_rewards == null || index < 0 || index >= _rewards.GetChildCount())
			return;

		Node rewardSlot = _rewards.GetChild(index);
		TextureRect texRect = FindSlotTextureRect(rewardSlot);
		SubViewportContainer container = FindSlotViewportContainer(rewardSlot);

		if (texRect != null)
		{
			texRect.Texture = icon;
			texRect.Visible = icon != null;
		}

		if (container != null)
		{
			container.Visible = false;
			ClearSubViewportModels(container.GetNodeOrNull<SubViewport>("SubViewport"));
		}
	}

	private void SetRewardSlotModel(int index, PackedScene modelScene)
	{
		if (_rewards == null || modelScene == null || index < 0 || index >= _rewards.GetChildCount())
			return;

		Node rewardSlot = _rewards.GetChild(index);
		TextureRect texRect = FindSlotTextureRect(rewardSlot);
		SubViewportContainer container = FindSlotViewportContainer(rewardSlot);

		if (texRect != null)
		{
			texRect.Texture = null;
			texRect.Visible = false;
		}

		if (container == null)
			return;

		container.Visible = true;

		SubViewport viewport = container.GetNodeOrNull<SubViewport>("SubViewport");
		if (viewport == null)
		{
			viewport = new SubViewport
			{
				Name = "SubViewport",
				TransparentBg = true,
				OwnWorld3D = true,
				Size = new Vector2I(128, 128),
				RenderTargetUpdateMode = SubViewport.UpdateMode.Always
			};
			container.AddChild(viewport);

			var camera = new Camera3D
			{
				Name = "Camera3D",
				Position = new Vector3(0f, 1.0f, 2.2f)
			};
			camera.LookAt(Vector3.Zero, Vector3.Up);
			viewport.AddChild(camera);

			var light = new DirectionalLight3D
			{
				Name = "DirectionalLight3D",
				Position = new Vector3(2f, 4f, 3f)
			};
			light.LookAt(Vector3.Zero, Vector3.Up);
			viewport.AddChild(light);
		}

		ClearSubViewportModels(viewport);

		if (modelScene.Instantiate() is Node3D modelInstance)
		{
			viewport.AddChild(modelInstance);
		}
	}

	private static void ClearSubViewportModels(SubViewport viewport)
	{
		if (viewport == null)
			return;

		foreach (Node child in viewport.GetChildren())
		{
			if (child is not Camera3D && child is not DirectionalLight3D)
				child.QueueFree();
		}
	}

	private Player ResolvePlayerTyped()
	{
		if (Owner is Player ownerPlayer)
			return ownerPlayer;

		Node root = GetTree()?.CurrentScene;
		if (root is Player directPlayer)
			return directPlayer;

		return root?.FindChild("*Player*", owned: false) as Player;
	}

	private CharacterBody3D ResolvePlayerReference()
	{
		if (Owner is Player ownerPlayer)
			return ownerPlayer;

		if (Owner is CharacterBody3D ownerBody)
			return ownerBody;

		Node root = GetTree()?.CurrentScene;
		if (root is Player directPlayer)
			return directPlayer;

		return root?.FindChild("*Player*", owned: false) as Player;
	}

	private void AddGold(int index)
	{
		Gold gold = GD.Load<Gold>("res://Resources/Items/Gold.tres");
		if (gold == null)
		{
			GD.PushWarning("Could not load Gold resource at res://Resources/Items/Gold.tres");
			return;
		}

		gold.PlayerReference = ResolvePlayerReference();
		SetRewardSlotModel(index, gold.Model);
		gold.Activate();
	}

	private bool TryGrantNewItem(int rewardIndex, Player player)
	{
		if (player == null || _rng.Randf() >= NewItemChance)
			return false;

		List<Slot> weaponSlots = new();
		List<Control> passiveSlots = new();
		HashSet<string> ownedTitles = new();

		CollectSlotsAndOwnedItems(player, weaponSlots, passiveSlots, ownedTitles);
		if (player.EquippedWeapon != null && !string.IsNullOrEmpty(player.EquippedWeapon.Title))
			ownedTitles.Add(player.EquippedWeapon.Title);

		bool canGiveWeapon = !_grantedNewWeaponThisChest && FindFreeWeaponSlot(weaponSlots) != null;
		bool canGivePassive = !_grantedNewPassiveThisChest && FindFreePassiveSlot(passiveSlots) != null;

		List<Weapon> availableWeapons = new();
		if (canGiveWeapon && UnlockableWeapons != null)
		{
			foreach (Weapon w in UnlockableWeapons)
			{
				if (w != null && !ownedTitles.Contains(w.Title))
					availableWeapons.Add(w);
			}
		}

		List<PassiveItem> availablePassives = new();
		if (canGivePassive && UnlockablePassives != null)
		{
			foreach (PassiveItem p in UnlockablePassives)
			{
				if (p != null && !ownedTitles.Contains(p.Title))
					availablePassives.Add(p);
			}
		}

		bool pickWeapon = availableWeapons.Count > 0 && (availablePassives.Count == 0 || _rng.Randf() < 0.5f);
		bool pickPassive = !pickWeapon && availablePassives.Count > 0;

		if (pickWeapon)
		{
			Slot freeSlot = FindFreeWeaponSlot(weaponSlots);
			Weapon chosen = availableWeapons[_rng.RandiRange(0, availableWeapons.Count - 1)];
			Weapon copy = chosen.Duplicate(true) as Weapon ?? chosen;
			copy.Slot = freeSlot;
			freeSlot.Item = copy;
			if (player.EquippedWeapon == null)
				player.EquippedWeapon = copy;

			_grantedNewWeaponThisChest = true;
			SetRewardSlotTexture(rewardIndex, copy.Icon);
			return true;
		}

		if (pickPassive)
		{
			Control freeSlot = FindFreePassiveSlot(passiveSlots);
			PassiveItem chosen = availablePassives[_rng.RandiRange(0, availablePassives.Count - 1)];
			PassiveItem copy = chosen.Duplicate(true) as PassiveItem ?? chosen;

			var itemProp = freeSlot.GetType().GetProperty("Item");
			if (itemProp != null && itemProp.CanWrite)
			{
				itemProp.SetValue(freeSlot, copy);
				_grantedNewPassiveThisChest = true;
				SetRewardSlotTexture(rewardIndex, copy.Icon);
				return true;
			}
		}

		return false;
	}

	private static Slot FindFreeWeaponSlot(List<Slot> weaponSlots)
	{
		foreach (Slot slot in weaponSlots)
		{
			if (slot.Item == null)
				return slot;
		}
		return null;
	}

	private static Control FindFreePassiveSlot(List<Control> passiveSlots)
	{
		foreach (Control slot in passiveSlots)
		{
			var itemProp = slot.GetType().GetProperty("Item");
			if (itemProp != null && itemProp.GetValue(slot) == null)
				return slot;
		}
		return null;
	}

	private static void CollectSlotsAndOwnedItems(
		Node node,
		List<Slot> weaponSlots,
		List<Control> passiveSlots,
		HashSet<string> ownedTitles)
	{
		foreach (Node child in node.GetChildren())
		{
			if (child is Control ctrl && child.GetType().Name == "PassiveSlot")
			{
				passiveSlots.Add(ctrl);
				var itemProp = ctrl.GetType().GetProperty("Item");
				if (itemProp?.GetValue(ctrl) is Item passiveItem && !string.IsNullOrEmpty(passiveItem.Title))
					ownedTitles.Add(passiveItem.Title);
			}
			else if (child is Slot slot)
			{
				weaponSlots.Add(slot);
				if (slot.Item != null && !string.IsNullOrEmpty(slot.Item.Title))
					ownedTitles.Add(slot.Item.Title);
			}

			CollectSlotsAndOwnedItems(child, weaponSlots, passiveSlots, ownedTitles);
		}
	}

	public void UpgradeItem(int start, int end)
	{
		if (_options == null || _rewards == null)
			return;

		Player player = ResolvePlayerTyped();

		for (int index = start; index < end; index++)
		{
			if (TryGrantNewItem(index, player))
				continue;

			List<Item> upgrades = _options.GetAvailableUpgrades();
			if (upgrades.Count == 0)
			{
				AddGold(index);
				continue;
			}

			int randomIndex = _rng.RandiRange(0, upgrades.Count - 1);
			Item selectedUpgrade = upgrades[randomIndex];

			SetRewardSlotTexture(index, selectedUpgrade.Icon);
			selectedUpgrade.UpgradeItem();
		}
	}

	public void ClearReward()
	{
		if (_rewards == null)
			return;

		for (int i = 0; i < _rewards.GetChildCount(); i++)
		{
			SetRewardSlotTexture(i, null);
		}
	}
}
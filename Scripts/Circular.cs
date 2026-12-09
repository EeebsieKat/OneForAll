using Godot;
using Godot.Collections;

[GlobalClass]
public partial class Circular : Weapon
{
	[Export] public float AngularSpeed = 120.0f;
	[Export] public float Radius = 3.0f;
	[Export] public float HeightOffset = 1.0f;
	[Export] public int Amount = 1;
	[Export] public bool SpinOrbiters = true;
	[Export] public float OrbiterSpinSpeed = 360.0f;

	private readonly Array<Projectile> _projectileReferences = new();
	private float _angle = 0.0f;
	private Node3D _lastSource;

	public void Reset()
	{
		while (_projectileReferences.Count > 0)
		{
			Projectile proj = _projectileReferences[0];
			_projectileReferences.RemoveAt(0);

			if (proj != null && GodotObject.IsInstanceValid(proj))
			{
				proj.QueueFree();
			}
		}
	}

	public void AddToPlayer(Node3D source)
	{
		if (source == null || !GodotObject.IsInstanceValid(source) || ProjectileNode == null)
			return;

		_lastSource = source;

		Node instantiated = ProjectileNode.Instantiate();
		if (instantiated is not Projectile projectile)
		{
			instantiated?.QueueFree();
			return;
		}

		projectile.Speed = 0.0f;
		projectile.Damage = Damage;
		projectile.Source = source;
		projectile.DestroyOnHit = false;
		projectile.Spin = SpinOrbiters;
		projectile.SpinSpeed = OrbiterSpinSpeed;
		projectile.Hide();

		_projectileReferences.Add(projectile);

		Node parent = source.GetTree()?.CurrentScene ?? (Node)source.GetParent();
		if (parent != null && GodotObject.IsInstanceValid(parent))
		{
			parent.CallDeferred(Node.MethodName.AddChild, projectile);
		}
	}

	public override void Activate(Node3D source, Node3D target, SceneTree sceneTree)
	{
		if (sceneTree == null || sceneTree.Paused)
			return;

		Node3D resolved = source ?? ResolveSource();
		if (resolved == null || !GodotObject.IsInstanceValid(resolved))
			return;

		_lastSource = resolved;
		EnsureOrbiterCount(resolved);
	}

	private Node3D ResolveSource()
	{
		if (_lastSource != null && GodotObject.IsInstanceValid(_lastSource))
			return _lastSource;

		if (Slot != null && GodotObject.IsInstanceValid(Slot))
		{
			Node current = Slot;
			while (current != null)
			{
				if (current is Node3D node3D && (current is Player || current.Name.ToString().Contains("Player")))
				{
					_lastSource = node3D;
					return _lastSource;
				}
				current = current.GetParent();
			}
		}

		Node root = (Engine.GetMainLoop() as SceneTree)?.CurrentScene;
		if (root?.FindChild("*Player*", owned: false) is Node3D foundPlayer)
		{
			_lastSource = foundPlayer;
			return _lastSource;
		}

		return null;
	}

	private void EnsureOrbiterCount(Node3D source)
	{
		for (int i = _projectileReferences.Count - 1; i >= 0; i--)
		{
			Projectile proj = _projectileReferences[i];
			if (proj == null || !GodotObject.IsInstanceValid(proj))
			{
				_projectileReferences.RemoveAt(i);
			}
		}

		while (_projectileReferences.Count > Amount)
		{
			int lastIndex = _projectileReferences.Count - 1;
			Projectile extra = _projectileReferences[lastIndex];
			_projectileReferences.RemoveAt(lastIndex);
			if (extra != null && GodotObject.IsInstanceValid(extra))
			{
				extra.QueueFree();
			}
		}

		while (_projectileReferences.Count < Amount)
		{
			AddToPlayer(source);
		}
	}

	public override void Update(double delta)
	{
		Node3D source = ResolveSource();
		if (source == null || !GodotObject.IsInstanceValid(source) || !source.IsInsideTree())
			return;

		EnsureOrbiterCount(source);
		if (_projectileReferences.Count == 0)
			return;

		_angle += AngularSpeed * (float)delta;

		int activeCount = _projectileReferences.Count;
		for (int i = 0; i < activeCount; i++)
		{
			Projectile proj = _projectileReferences[i];
			if (proj == null || !GodotObject.IsInstanceValid(proj))
				continue;

			float offsetDeg = i * (360.0f / Mathf.Max(1, Amount));
			float totalRad = Mathf.DegToRad(_angle + offsetDeg);

			Vector3 orbitPos = source.GlobalPosition + new Vector3(
				Radius * Mathf.Cos(totalRad),
				HeightOffset,
				Radius * Mathf.Sin(totalRad)
			);

			proj.Damage = Damage;
			proj.Spin = SpinOrbiters;
			proj.SpinSpeed = OrbiterSpinSpeed;

			if (proj.IsInsideTree())
			{
				proj.GlobalPosition = orbitPos;
				proj.Show();
			}
		}
	}

	public override void UpgradeItem(Upgrade chosenUpgrade)
	{
		if (MaxLevelReached())
		{
			if (Evolution != null)
			{
				Slot targetSlot = Slot ?? FindSlotHoldingThis(Engine.GetMainLoop() as SceneTree);
				if (targetSlot != null)
				{
					Reset();
					Evolution.Slot = targetSlot;
					targetSlot.Item = Evolution;
				}
			}
			return;
		}

		if (!IsUpgradable() || chosenUpgrade == null)
			return;

		Damage += chosenUpgrade.Damage;
		Cooldown += chosenUpgrade.Cooldown;

		if (chosenUpgrade is CircularUpgrade circularUpgrade)
		{
			AngularSpeed += circularUpgrade.AngularSpeed;
			Amount += circularUpgrade.Amount;
			Radius += circularUpgrade.Radius;
		}

		Level += 1;

		Node3D source = ResolveSource();
		if (source != null && GodotObject.IsInstanceValid(source))
		{
			EnsureOrbiterCount(source);
		}
	}

	private Slot FindSlotHoldingThis(SceneTree tree)
	{
		if (tree?.CurrentScene == null)
			return null;

		return FindSlotRecursive(tree.CurrentScene);
	}

	private Slot FindSlotRecursive(Node node)
	{
		foreach (Node child in node.GetChildren())
		{
			if (child is Slot slot && slot.Item == this)
				return slot;

			Slot found = FindSlotRecursive(child);
			if (found != null)
				return found;
		}
		return null;
	}
}
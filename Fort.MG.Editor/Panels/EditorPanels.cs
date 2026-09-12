using Fort.MG.Editor.Fields;
using Fort.MG.EntitySystem;
using Fort.MG.Gui;
using Microsoft.Xna.Framework;

namespace Fort.MG.Editor.Panels;

/// <summary>
/// Base for the editor's floating panels. Each panel owns a <see cref="Window"/> that the
/// <see cref="EntityEditorSystem"/> adds to its canvas, and refreshes itself from the session.
///
/// The window only paints chrome and hosts a single vertical <see cref="StackPanel"/>: the base
/// panel layout places every positionless child at the same content origin, so the panel's rows have
/// to be stacked explicitly.
/// </summary>
public abstract class EditorPanel
{
	protected readonly EntityEditorSession Session;

	public Window Window { get; }

	/// <summary>Vertical host for the panel's rows.</summary>
	protected StackPanel Content { get; }

	protected EditorPanel(EntityEditorSession session, string title, Vector2 position, Vector2 size)
	{
		Session = session;
		Window = new Window
		{
			Name = title,
			Title = title,
			Position = position,
			Size = size,
		};

		Content = new StackPanel
		{
			Orientation = Orientation.Vertical,
			Spacing = 4,
		};
		Window.Children.Add(Content);
	}

	/// <summary>Called once per frame while the editor is open.</summary>
	public virtual void Update()
	{
	}

	protected static Button MakeButton(string text, Action onClick, float width = 76f)
	{
		var button = new Button { Text = text, Size = new Vector2(width, 24f) };
		button.Clicked += onClick;
		return button;
	}

	protected static Label RowLabel(string text) => new()
	{
		Text = text,
		Size = new Vector2(130f, 20f),
	};
}

/// <summary>Save / reload / undo / redo / new, plus add-child and delete for the selected entity.</summary>
public sealed class ToolbarPanel : EditorPanel
{
	private readonly Button _undo;
	private readonly Button _redo;

	public ToolbarPanel(EntityEditorSession session, Vector2 position)
		: base(session, "Editor", position, new Vector2(660f, 70f))
	{
		var row = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Spacing = 4,
		};

		row.Children.Add(MakeButton("Save", () => Session.Save()));
		row.Children.Add(MakeButton("Reload", () => Session.Reload()));

		_undo = MakeButton("Undo", () => Session.Undo());
		_redo = MakeButton("Redo", () => Session.Redo());
		row.Children.Add(_undo);
		row.Children.Add(_redo);

		row.Children.Add(MakeButton("New", () => Session.NewTemplate("untitled")));
		row.Children.Add(MakeButton("Add Child", OnAddChild, 90f));
		row.Children.Add(MakeButton("Delete", OnDelete));

		Content.Children.Add(row);
	}

	private void OnAddChild()
	{
		if (Session.SelectedEntity != null)
			Session.AddChild(Session.SelectedEntity);
	}

	private void OnDelete()
	{
		if (Session.SelectedEntity != null)
			Session.RemoveEntity(Session.SelectedEntity);
	}

	public override void Update()
	{
		_undo.IsEnabled = Session.CanUndo;
		_redo.IsEnabled = Session.CanRedo;
	}
}

/// <summary>Lists the mapped template files and loads the clicked one.</summary>
public sealed class TemplateBrowserPanel : EditorPanel
{
	private readonly ListBox _list = new() { ItemSpacing = 2, Size = new Vector2(200f, 200f) };

	private List<string> _names = new();
	private bool _suppressSelection;

	public TemplateBrowserPanel(EntityEditorSession session, Vector2 position)
		: base(session, "Templates", position, new Vector2(220f, 290f))
	{
		_list.SelectionChanged += _ => OnSelected();
		Content.Children.Add(_list);
		Content.Children.Add(MakeButton("Refresh", Refresh, 100f));
		Refresh();
	}

	public void Refresh()
	{
		_names = new List<string>(Session.GetTemplateNames());

		_suppressSelection = true;
		_list.Items.Clear();
		_list.SelectedIndex = -1;

		foreach (var name in _names)
			_list.AddItem(new Label { Text = name });

		_suppressSelection = false;
	}

	private void OnSelected()
	{
		if (_suppressSelection)
			return;

		var index = _list.SelectedIndex;
		if (index < 0 || index >= _names.Count)
			return;

		Session.LoadTemplate(_names[index]);
	}
}

/// <summary>Depth-first tree of the working entity and its children; click selects an entity.</summary>
public sealed class HierarchyPanel : EditorPanel
{
	private readonly ListBox _list = new() { ItemSpacing = 2, Size = new Vector2(220f, 200f) };
	private readonly List<Entity> _entities = new();

	private int _lastStructure = -1;
	private bool _suppressSelection;

	public HierarchyPanel(EntityEditorSession session, Vector2 position)
		: base(session, "Hierarchy", position, new Vector2(240f, 300f))
	{
		_list.SelectionChanged += _ => OnSelected();
		Content.Children.Add(_list);
		Content.Children.Add(MakeButton("Add Child", () =>
		{
			if (Session.SelectedEntity != null)
				Session.AddChild(Session.SelectedEntity);
		}, 100f));
	}

	public override void Update()
	{
		if (Session.StructureVersion != _lastStructure)
			Rebuild();
	}

	private void Rebuild()
	{
		_lastStructure = Session.StructureVersion;

		_entities.Clear();
		_suppressSelection = true;
		_list.Items.Clear();
		_list.SelectedIndex = -1;

		if (Session.Root != null)
		{
			foreach (var entity in EntityEditorSession.Flatten(Session.Root))
			{
				_entities.Add(entity);
				_list.AddItem(new Label
				{
					Text = new string(' ', Depth(entity) * 2) + (entity.Name ?? "<unnamed>"),
					Foreground = ReferenceEquals(entity, Session.SelectedEntity)
						? Color.Orange
						: (Color?)null,
				});
			}
		}

		_suppressSelection = false;
	}

	private void OnSelected()
	{
		if (_suppressSelection)
			return;

		var index = _list.SelectedIndex;
		if (index < 0 || index >= _entities.Count)
			return;

		Session.Select(_entities[index]);
	}

	private static int Depth(Entity entity)
	{
		var depth = 0;
		var parent = entity.Parent;
		while (parent != null)
		{
			depth++;
			parent = parent.Parent;
		}

		return depth;
	}
}

/// <summary>
/// Shows the selected entity: its name, its transform (serialized via TransformData, so it is not a
/// component field), and one <see cref="PropertyRow"/> per serializable component field.
/// </summary>
public sealed class InspectorPanel : EditorPanel
{
	private readonly StackPanel _content = new() { Spacing = 3 };
	private readonly Dropdown _addComponent = new();

	private Entity? _lastEntity;
	private Component? _lastComponent;
	private int _lastComponentCount = -1;

	public InspectorPanel(EntityEditorSession session, Vector2 position)
		: base(session, "Inspector", position, new Vector2(380f, 470f))
	{
		_addComponent.SetItems(ComponentFieldModel.GetComponentNames());
		_addComponent.SelectionChanged += name =>
		{
			if (name != null)
				Session.AddComponent(name);
		};

		Content.Children.Add(_content);
		Content.Children.Add(new Label { Text = "add component" });
		Content.Children.Add(_addComponent);

		Rebuild();
	}

	public override void Update()
	{
		var entity = Session.SelectedEntity;
		var component = Session.SelectedComponent;
		var count = entity?.Components.Count ?? 0;

		// Deliberately keyed on identity + component count rather than a version counter: a rename or
		// a field edit must NOT rebuild the panel, or the TextBox being typed into would be destroyed.
		if (ReferenceEquals(entity, _lastEntity) && ReferenceEquals(component, _lastComponent) &&
		    count == _lastComponentCount)
			return;

		Rebuild();
	}

	private void Rebuild()
	{
		var entity = Session.SelectedEntity;
		_lastEntity = entity;
		_lastComponent = Session.SelectedComponent;
		_lastComponentCount = entity?.Components.Count ?? 0;

		_content.Children.Clear();

		if (entity == null)
		{
			_content.Children.Add(new Label { Text = "no entity selected", Foreground = Color.Gray });
			return;
		}

		var nameRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
		nameRow.Children.Add(RowLabel("name"));
		nameRow.Children.Add(FieldWidgets.MakeTextBox(entity.Name ?? string.Empty, text => Session.SetEntityName(entity, text)));
		_content.Children.Add(nameRow);

		_content.Children.Add(new Label { Text = "transform", Foreground = Color.DarkKhaki });
		_content.Children.Add(VectorRow("position",
			[entity.Transform.LocalPosition3.X, entity.Transform.LocalPosition3.Y, entity.Transform.LocalPosition3.Z],
			parts => new Vector3(parts[0], parts[1], parts[2]),
			value =>
			{
				entity.Transform.LocalPosition3 = (Vector3)value;
				Session.Commit();
			}));
		_content.Children.Add(VectorRow("size",
			[entity.Transform.Size.X, entity.Transform.Size.Y],
			parts => new Vector2(parts[0], parts[1]),
			value =>
			{
				entity.Transform.Size = (Vector2)value;
				Session.Commit();
			}));

		foreach (var component in entity.Components)
		{
			if (component is Transform)
				continue;

			_content.Children.Add(ComponentHeader(component));

			var fields = ComponentFieldModel.GetFields(component.GetType());
			if (fields.Count == 0)
			{
				_content.Children.Add(new Label { Text = "  (no serializable fields)", Foreground = Color.Gray });
				continue;
			}

			foreach (var field in fields)
				_content.Children.Add(new PropertyRow(Session, component, field));
		}
	}

	private StackPanel ComponentHeader(Component component)
	{
		var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
		row.Children.Add(new Label
		{
			Text = ComponentFieldModel.GetComponentTypeName(component.GetType()) + ":",
			Foreground = Color.DarkKhaki,
		});
		row.Children.Add(MakeButton("remove", () => Session.RemoveComponent(component), 70f));
		return row;
	}

	private static StackPanel VectorRow(string label, float[] initial, Func<float[], object> build, Action<object> commit)
	{
		var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
		row.Children.Add(RowLabel(label));
		row.Children.Add(FieldWidgets.MakeNumericVectorRow(initial, build, commit));
		return row;
	}
}

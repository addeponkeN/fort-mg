using Fort.MG.Network.Messages;
using Microsoft.Xna.Framework;

namespace Fort.MG.EntitySystem;

public class BaseObject
{
    internal bool InitedFirstFrame = false;
    internal bool Inited;

    public bool Enabled { get; set; } = true;
    public bool MarkedForDestroy { get; internal set; }
    public bool HasDestroyed { get; internal set; }

    /// <summary>
    /// One time init - called when the entity object is created - once ever.
    /// </summary>
    public virtual void Init() { Inited = true; }

    /// <summary>
    /// Called on the first frame after Init
    /// </summary>
    public virtual void Start()
    {
        InitedFirstFrame = true;
    }

    /// <summary>
    /// Marks the object as destroyed, preventing further operations that require it to be active
    /// </summary>
    public virtual void Destroy()
    {
        MarkedForDestroy = true;
    }

    internal virtual void UpdateFirstFrame(IGameContext t)
    {
        if (!InitedFirstFrame)
        {
            Start();
            InitedFirstFrame = true;
        }
    }

    public virtual void Update(IGameContext t)
    {
        if (!InitedFirstFrame)
        {
            Start();
            InitedFirstFrame = true;
        }
    }

    public virtual void DrawGizmos() { }

}


public class Entity : BaseObject
{
    internal bool _isInstantiated;

    private Entity? _parent;
    internal List<Entity>? _children;

    internal EntityCollection _collection;

    public EntityId Id { get; set; }
    public EntityType Type { get; set; }
    public string Name { get; set; }

    public Entity? Parent
    {
        get => _parent;
        set
        {
            // set parent to null - disconnect
            if (value == null)
            {
                if (_parent == null)
                    return;
                DisconnectParent();
                _parent.DisconnectChild(this);
                return;
            }

            // set parent - already set - disconnect previous parent
            if (_parent != null)
            {
                DisconnectParent();
                _parent.DisconnectChild(this);
            }

            // set parent
            ConnectParent(value);
            _parent!.ConnectChild(this);
        }
    }

    public Entity AddChild()
    {
        var child = Instantiate();
        child.Parent = this;
        return child;
    }

    public List<Component> Components;
    public Transform Transform;

    public Entity()
    {
        Components = new List<Component>();
    }

    public virtual T GetComponent<T>(string name) where T : Component
    {
        for (int i = 0; i < Components.Count; i++)
        {
            var comp = Components[i];
            if (comp is T retComp && comp.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                return retComp;
        }

        return null!;
    }

    public virtual T GetComponent<T>() where T : Component
    {
        for (int i = 0; i < Components.Count; i++)
        {
            var comp = Components[i];
            if (comp is T retComp && string.IsNullOrEmpty(retComp.Name))
                return retComp;
        }

        return null!;
    }

    public virtual T AddComponent<T>() where T : Component, new()
    {
        var comp = Component.Create<T>();
        comp.Entity = this;

        if (comp is IFortRenderable renderable)
        {
            _collection?.AddRenderable(renderable);
        }

        if (!comp.Inited)
        {
            comp.Init();
            comp.Inited = true;
        }

        Components.Add(comp);
        comp.OnAdded();
        return comp;
    }

    public virtual void AddComponent(Component comp)
    {
        comp.Entity = this;

        if (comp is IFortRenderable renderable)
        {
            _collection?.AddRenderable(renderable);
        }

        if (!comp.Inited)
        {
            comp.Init();
            comp.Inited = true;
        }

        Components.Add(comp);
        comp.OnAdded();
    }

    /// <summary>
    /// used by the EntitySerializer
    /// </summary>
    internal void AddComponentViaSerializer(Component comp)
    {
        comp.Entity = this;

        if (comp is IFortRenderable renderable)
        {
            _collection?.AddRenderable(renderable);
        }

        // init and onadded will be called after all components has been added

        Components.Add(comp);
    }

    public virtual void RemoveComponent(Component comp)
    {
        if (!comp.MarkedForDestroy)
            comp.Destroy();
        comp.OnDestroyed();

        if (comp is IFortRenderable renderable)
        {
            _collection?.RemoveRenderable(renderable);
        }

        Components.Remove(comp);
    }

    /// <summary>
    /// initialize
    /// </summary>
    public override void Init()
    {
        base.Init();
    }

    /// <summary>
    /// on first frame
    /// </summary>
    public override void Start()
    {
        base.Start();
    }

    /// <summary>
    /// Mark to destroy
    /// </summary>
    public override void Destroy()
    {
        base.Destroy();
        if (_children != null)
            for (int i = 0; i < _children.Count; i++)
            {
                _children[i].Destroy();
            }
    }

    /// <summary>
    /// When it gets removed from the entity collection
    /// </summary>
    public virtual void OnDestroyed()
    {
        if (HasDestroyed)
        {
            //Log.W($"entity tried to destroy more than once - {GetType().Name} ");
            return;
        }

        HasDestroyed = true;
        for (int i = 0; i < Components.Count; i++)
        {
            var comp = Components[i];
            comp.OnDestroyed();
            if (comp is IFortRenderable renderable)
            {
                _collection.RemoveRenderable(renderable);
            }
        }
        Components.Clear();
    }

    public override void Update(IGameContext t)
    {
        base.Update(t);

        Transform?.Update(t);

        for (int i = 0; i < Components.Count; i++)
        {
            var c = Components[i];
            if (!c.InitedFirstFrame)
                c.UpdateFirstFrame(t);
        }

        for (int i = 0; i < Components.Count; i++)
        {
            var c = Components[i];
            if (c.MarkedForDestroy)
            {
                RemoveComponent(c);
                i--;
                continue;
            }

            if (c.Enabled)
                c.Update(t);
        }
    }

    public override void DrawGizmos()
    {
        base.DrawGizmos();
        foreach (var component in Components)
        {
            if (component.Enabled)
                component.DrawGizmos();
        }
    }

    /// <summary>
    /// Create an Entity with a component attached
    /// </summary>
    public static T Create<T>() where T : Component, new()
    {
        var ent = Create();
        return ent.AddComponent<T>();
    }

    /// <summary>
    /// Instantiate an entity with a component attached
    /// </summary>
    public static T Instantiate<T>() where T : Component, new()
    {
        var ent = Instantiate();
        return ent.AddComponent<T>();
    }

    /// <summary>
    /// Create an entity
    /// </summary>
    public static Entity Create()
    {
        var t = new Entity(); // PoolManager<T>.Spawn();
        t.Spawn();
        t.Init();
        return t;
    }

    /// <summary>
    /// Create and instantiate an entity
    /// </summary>
    public static Entity Instantiate()
    {
        var ent = Create();
        return Instantiate(ent);
    }

    /// <summary>
    /// Instantiate an existing entity. Adds it to <paramref name="target"/> if provided,
    /// otherwise defaults to the current scene's entity manager (existing behavior).
    /// </summary>
    public static Entity Instantiate(Entity existingEnt, EntityManager? target = null)
    {
        target ??= FortEngine.SceneManager.Scene.EntityManagerSystem;
        target.Add(existingEnt);
        existingEnt._isInstantiated = true;

        if (existingEnt._children != null)
            for (int i = 0; i < existingEnt._children.Count; i++)
            {
                var child = existingEnt._children[i];
                if (!child._isInstantiated)
                    Instantiate(child, target);
            }

        return existingEnt;
    }

    private void DisconnectParent()
    {
        if (Parent == null)
            return;

        _parent = null;
    }

    private void DisconnectChild(Entity child)
    {
        if (_children == null) return;
        _children.Remove(child);
    }

    private void ConnectChild(Entity child)
    {
        _children ??= new();
        if (_children.Contains(child))
        {
            Logger.Warn($"Tried to connect child twice ({child} -> {this})");
            return;
        }

        _children.Add(child);
    }

    private void ConnectParent(Entity parent)
    {
        _parent = parent;
    }

    internal virtual void Spawn()
    {
        Parent = null;
        MarkedForDestroy = false;
        InitedFirstFrame = false;
        // UpdateLife = true;
        // Life = new AgoLife();
        Transform = null;
        Enabled = true;

        SetupTransform();
    }

    protected void SetupTransform()
    {
        Transform = Component.Create<Transform>();
        Transform.Entity = this;
        Transform.Init();
        Transform.Position3 = Vector3.Zero;
        Transform.LocalPosition3 = Vector3.Zero;
        Transform.Size = Vector2.Zero;
        Transform.CalculateWorldPosition();
        AddComponent(Transform);
    }

    public virtual void Free()
    {
        Parent = null;
        Transform = null;
    }

    public override string ToString()
    {
        var firstCompName = Components.Count > 1 ? Components[1].GetType().Name : "transform";
        return $"({Id}){Name}-{firstCompName} ({Transform.Position})";
    }

    public IReadOnlyList<Entity> GetChildren()
    {
        // _children is allocated lazily by ConnectChild, so a leaf entity has none. Return an empty
        // list rather than null: callers (and template serialization) iterate this without a null
        // check, which previously threw NullReferenceException when saving any childless entity.
        return _children ?? (IReadOnlyList<Entity>)Array.Empty<Entity>();
    }
}
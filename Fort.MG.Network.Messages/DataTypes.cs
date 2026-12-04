using Fort.Network;

// Wire ids use the reserved 100–199 band for Fort.MG engine/DTO messages; host applications
// (e.g. Timber) own 1–99. Every id is explicit so MessageFactory.IdMapHash cannot change
// between builds. See NetDataAttribute / MessageFactory for the full band convention.

namespace Fort.MG.Network.Messages;

[NetData(105)]
public partial struct EntityId
{
    public static implicit operator ushort(EntityId id) => id.Id;
    public static implicit operator EntityId(ushort id) => new() { Id = id };
    public ushort Id;
}

[NetData(106)]
public partial struct EntityType
{
    public static implicit operator byte(EntityType type) => type.Type;
    public static implicit operator EntityType(byte type) => new() { Type = type };
    public byte Type;
}

[NetData(107)]
public partial struct NetPosition
{
    public float X;
    public float Y;
}

[NetData(108)]
public partial struct NetDirection
{
    public byte Direction;
}

using Fort.Network;

// Wire ids use the reserved 100–199 band for Fort.MG engine/DTO messages; host applications
// (e.g. Timber) own 1–99. Every id is explicit so MessageFactory.IdMapHash cannot change
// between builds. See NetDataAttribute / MessageFactory for the full band convention.

namespace Fort.MG.Network.Messages;

[NetData(100)]
public partial struct EntitySpawnMessage
{
    public EntityId Id;
    public EntityType Type;
    public NetPosition Position;
}

[NetData(101)]
public partial struct EntityRemoveMessage
{
    public EntityId Id;
}

[NetData(102)]
public partial struct EntityPositionMessage
{
    public EntityId Id;
    public NetPosition Position;
}

[NetData(103)]
public partial struct EntityPositionSmoothMessage
{
    public EntityId Id;
    public NetPosition Position;
}

[NetData(104)]
public partial struct EntityStateMessage
{
    public EntityId Id;
    public byte State;
}

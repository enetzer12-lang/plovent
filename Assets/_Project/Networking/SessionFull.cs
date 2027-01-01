using Unity.Netcode;

namespace Game.Networking
{
    /// <summary>Tells a client why the server is about to close its connection.</summary>
    [CustomMessage]
    public partial struct SessionFull
    {
        public int MaxPlayers;
    }
}

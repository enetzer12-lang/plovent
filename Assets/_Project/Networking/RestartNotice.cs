using Unity.Netcode;

namespace Game.Networking
{
    /// <summary>Tells the players that the server will restart for an update.</summary>
    [CustomMessage]
    public partial struct RestartNotice
    {
        public int Seconds;
    }
}

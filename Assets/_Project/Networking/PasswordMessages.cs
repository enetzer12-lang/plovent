using Unity.Collections;
using Unity.Netcode;

namespace Game.Networking
{
    // Netcode carries only messages of this kind before the server has approved a connection.

    /// <summary>Server to client: prove that you know the password.</summary>
    public struct PasswordChallenge : IApprovalRpcCommand
    {
        public FixedString64Bytes Challenge;
    }

    /// <summary>Client to server: the proof.</summary>
    public struct PasswordAnswer : IApprovalRpcCommand
    {
        public FixedString64Bytes Proof;
    }

    /// <summary>Server to client: the proof was wrong, and the connection is about to close.</summary>
    public struct PasswordRefused : IApprovalRpcCommand
    {
    }
}

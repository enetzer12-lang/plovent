using System;
using System.Security.Cryptography;
using System.Text;

namespace Game.Networking
{
    /// <summary>
    /// Lets a client prove that it knows the password without sending it. The server asks with a new random
    /// challenge each time, so a recorded answer is worthless later.
    /// </summary>
    public static class SessionPassword
    {
        private const int ChallengeBytes = 32;

        public static string NewChallenge()
        {
            var bytes = new byte[ChallengeBytes];
            using (RandomNumberGenerator random = RandomNumberGenerator.Create())
            {
                random.GetBytes(bytes);
            }

            return Convert.ToBase64String(bytes);
        }

        public static string Prove(string password, string challenge)
        {
            using var hash = new HMACSHA256(Encoding.UTF8.GetBytes(password));
            return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(challenge)));
        }

        public static bool IsProof(string proof, string password, string challenge)
        {
            return CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(proof), Encoding.UTF8.GetBytes(Prove(password, challenge)));
        }
    }
}

using UnityEngine;

namespace Game.Modes
{
    /// <summary>Asks for a server's address and password, and remembers the last ones on this computer.</summary>
    internal sealed class ConnectionForm
    {
        private const string AddressKey = "online.address";
        private const string PasswordKey = "online.password";

        private string address = PlayerPrefs.GetString(AddressKey, "");
        private string password = PlayerPrefs.GetString(PasswordKey, "");

        public string Address => address.Trim();
        public string Password => password.Trim();

        /// <returns>True when the player wants to join.</returns>
        public bool Draw(MenuPage page)
        {
            // Before the fields, because the one being typed in would take the key.
            Event now = Event.current;
            bool enter = now.type == EventType.KeyDown && now.keyCode is (KeyCode.Return or KeyCode.KeypadEnter);

            page.Text(new Rect(0f, 170f, MenuPage.Width, 48f), "Server address");
            address = page.Field(new Rect(0f, 225f, MenuPage.Width, 60f), address);
            page.Text(new Rect(0f, 312f, MenuPage.Width, 48f), "Password");
            password = page.HiddenField(new Rect(0f, 367f, MenuPage.Width, 60f), password);
            GUI.enabled = Address.Length > 0;
            bool join = page.Button(new Rect(0f, 470f, MenuPage.Width, 68f), "Join") || (enter && GUI.enabled);
            GUI.enabled = true;
            if (join)
            {
                PlayerPrefs.SetString(AddressKey, Address);
                PlayerPrefs.SetString(PasswordKey, Password);
            }

            return join;
        }
    }
}

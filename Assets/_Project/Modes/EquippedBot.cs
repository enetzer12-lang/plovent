#if DEVELOPMENT_BUILD || UNITY_EDITOR
using Game.Core;

namespace Game.Modes
{
    /// <summary>Gives a bot a loadout.</summary>
    public sealed class EquippedBot : ICommandSource
    {
        private readonly ICommandSource bot;
        private readonly Loadout loadout;

        public EquippedBot(ICommandSource bot, Loadout loadout)
        {
            this.bot = bot;
            this.loadout = loadout;
        }

        public PlayerCommand NextCommand()
        {
            PlayerCommand command = bot.NextCommand();
            command.Loadout = loadout;
            command.HasLoadout = true;
            return command;
        }
    }
}
#endif

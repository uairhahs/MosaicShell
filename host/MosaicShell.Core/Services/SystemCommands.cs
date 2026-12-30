namespace MosaicShell.Core.Services
{
    public enum SystemCommand
    {
        Lock,
        Sleep,
        LogOut,
        Restart,
        ShutDown,
        EmptyBin,
    }

    /// <summary>What a launcher can ask of the whole computer.</summary>
    public interface ISystemCommands
    {
        /// <summary>Whether this desktop has a way to do it.</summary>
        bool Offers(SystemCommand command);

        /// <summary>Asks for it, and says whether the request went out.</summary>
        bool Run(SystemCommand command);
    }

    public sealed class NoSystemCommands : ISystemCommands
    {
        public bool Offers(SystemCommand command)
        {
            return false;
        }

        public bool Run(SystemCommand command)
        {
            return false;
        }
    }
}

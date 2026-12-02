using NzbDrone.Core.Messaging.Commands;

namespace NzbDrone.Core.MediaFiles.Commands
{
    // Queued when Calibre is turned off for a root folder: its files are then ordinary
    // files, so their Calibre ids must not keep Calibre-only handling switched on.
    public class ClearCalibreIdsCommand : Command
    {
        public ClearCalibreIdsCommand()
        {
        }

        public ClearCalibreIdsCommand(string rootFolderPath)
        {
            RootFolderPath = rootFolderPath;
        }

        public string RootFolderPath { get; set; }
    }
}

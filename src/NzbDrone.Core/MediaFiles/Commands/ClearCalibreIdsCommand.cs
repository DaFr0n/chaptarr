using NzbDrone.Core.Messaging.Commands;

namespace NzbDrone.Core.MediaFiles.Commands
{
    // Queued when Calibre is turned off for a root folder: its files are then ordinary
    // files, so their Calibre ids must not keep Calibre-only handling switched on.
    // Also queued when the folder is pointed at another Calibre library, where the same
    // ids belong to other books.
    public class ClearCalibreIdsCommand : Command
    {
        public ClearCalibreIdsCommand()
        {
        }

        public ClearCalibreIdsCommand(string rootFolderPath, bool libraryChanged = false)
        {
            RootFolderPath = rootFolderPath;
            LibraryChanged = libraryChanged;
        }

        public string RootFolderPath { get; set; }
        public bool LibraryChanged { get; set; }
    }
}

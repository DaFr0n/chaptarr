using System.Linq;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.MediaFiles.Commands;
using NzbDrone.Core.Messaging.Commands;
using NzbDrone.Core.RootFolders;

namespace NzbDrone.Core.MediaFiles
{
    public class ClearCalibreIdsService : IExecute<ClearCalibreIdsCommand>
    {
        private readonly IMediaFileService _mediaFileService;
        private readonly IRootFolderService _rootFolderService;
        private readonly Logger _logger;

        public ClearCalibreIdsService(IMediaFileService mediaFileService, IRootFolderService rootFolderService, Logger logger)
        {
            _mediaFileService = mediaFileService;
            _rootFolderService = rootFolderService;
            _logger = logger;
        }

        public void Execute(ClearCalibreIdsCommand message)
        {
            if (message.RootFolderPath.IsNullOrWhiteSpace())
            {
                return;
            }

            // Calibre may have been switched back on before this ran.
            var rootFolder = _rootFolderService.All().FirstOrDefault(x => x.Path.PathEquals(message.RootFolderPath));
            if (rootFolder?.IsCalibreLibrary == true)
            {
                _logger.Debug("Root folder {0} is a Calibre library again; keeping Calibre ids", message.RootFolderPath);
                return;
            }

            var files = _mediaFileService.GetFilesWithBasePath(message.RootFolderPath)
                .Where(x => x.CalibreId > 0)
                .ToList();

            if (!files.Any())
            {
                return;
            }

            files.ForEach(x => x.CalibreId = 0);
            _mediaFileService.Update(files);

            _logger.Info("Calibre is no longer used for {0}; cleared Calibre ids from {1} file(s)", message.RootFolderPath, files.Count);
        }
    }
}

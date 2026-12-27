using System.Collections.Generic;
using System.Linq;
using NLog;
using NzbDrone.Common.Cache;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Books.Calibre;
using NzbDrone.Core.MediaFiles.Commands;
using NzbDrone.Core.Messaging.Commands;
using NzbDrone.Core.RootFolders;

namespace NzbDrone.Core.MediaFiles
{
    public class ClearCalibreIdsService : IExecute<ClearCalibreIdsCommand>
    {
        private readonly IMediaFileService _mediaFileService;
        private readonly IRootFolderService _rootFolderService;
        private readonly IManageCommandQueue _commandQueueManager;
        private readonly ICached<CalibreBook> _calibreBookCache;
        private readonly Logger _logger;

        public ClearCalibreIdsService(IMediaFileService mediaFileService, IRootFolderService rootFolderService, IManageCommandQueue commandQueueManager,
                                      ICacheManager cacheManager, Logger logger)
        {
            _mediaFileService = mediaFileService;
            _rootFolderService = rootFolderService;
            _commandQueueManager = commandQueueManager;
            _calibreBookCache = cacheManager.GetCache<CalibreBook>(typeof(CalibreProxy));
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
            var isCalibreLibrary = rootFolder?.IsCalibreLibrary == true;
            if (isCalibreLibrary && !message.LibraryChanged)
            {
                _logger.Debug("Root folder {0} is a Calibre library again; keeping Calibre ids", message.RootFolderPath);
                return;
            }

            // Scans copy ids from this cache, which would bring the old ones back.
            _calibreBookCache.Clear();

            var files = _mediaFileService.GetFilesWithBasePath(message.RootFolderPath)
                .Where(x => x.CalibreId > 0)
                .ToList();

            if (files.Any())
            {
                files.ForEach(x => x.CalibreId = 0);
                _mediaFileService.Update(files);

                _logger.Info("{0} {1}; cleared Calibre ids from {2} file(s)",
                    isCalibreLibrary ? "The Calibre library changed for" : "Calibre is no longer used for", message.RootFolderPath, files.Count);
            }

            if (isCalibreLibrary)
            {
                // Only after the old ids are gone, so the scan's new ids are not cleared.
                _commandQueueManager.Push(new RescanFoldersCommand(new List<string> { rootFolder.Path }, FilterFilesType.None, null, true));
            }
        }
    }
}

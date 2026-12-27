using System.Collections.Generic;
using System.Linq;
using NLog;
using NUnit.Framework;
using NzbDrone.Common.Cache;
using NzbDrone.Core.Books.Calibre;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MediaFiles.Commands;
using NzbDrone.Core.Messaging.Commands;
using NzbDrone.Core.RootFolders;
using static Chaptarr.Core.Test.Common.InterfaceProxy;

namespace Chaptarr.Core.Test.MediaFiles
{
    // Turning Calibre off for a root folder makes its files ordinary files again.
    [TestFixture]
    public class ClearCalibreIdsServiceFixture
    {
        private const string LibraryPath = "/calibre";

        private List<BookFile> _files;
        private List<BookFile> _updated;
        private RootFolder _rootFolder;
        private ICached<CalibreBook> _idCache;
        private List<RescanFoldersCommand> _rescans;

        [SetUp]
        public void SetUp()
        {
            _files = new List<BookFile>
            {
                new() { Id = 1, Path = "/calibre/Frank Herbert/Dune (12)/Dune.epub", CalibreId = 12 },
                new() { Id = 2, Path = "/calibre/Frank Herbert/Notes.epub", CalibreId = 0 }
            };
            _updated = null;
            _rescans = new List<RescanFoldersCommand>();
            _rootFolder = new RootFolder { Path = LibraryPath, IsCalibreLibrary = false };
        }

        private ClearCalibreIdsService CreateService()
        {
            var mediaFiles = Proxy<IMediaFileService>((m, a) =>
            {
                if (m.Name == nameof(IMediaFileService.GetFilesWithBasePath))
                {
                    Assert.That(a[0], Is.EqualTo(LibraryPath));
                    return _files;
                }

                if (m.Name == nameof(IMediaFileService.Update) && a[0] is List<BookFile> files)
                {
                    _updated = files;
                    return null;
                }

                throw new AssertionException(m.Name);
            });

            var rootFolders = Proxy<IRootFolderService>((m, a) =>
                m.Name == nameof(IRootFolderService.All) ? new List<RootFolder> { _rootFolder } : throw new AssertionException(m.Name));

            var cache = new CacheManager();
            _idCache = cache.GetCache<CalibreBook>(typeof(CalibreProxy));
            _idCache.Set(_files[0].Path, new CalibreBook { Id = 12 });

            var commands = Proxy<IManageCommandQueue>((m, a) =>
            {
                Assert.That(_files.All(x => x.CalibreId == 0), Is.True, "The rescan must not start while old ids remain");
                _rescans.Add((RescanFoldersCommand)a[0]);
                return null;
            });

            return new ClearCalibreIdsService(mediaFiles, rootFolders, commands, cache, LogManager.GetCurrentClassLogger());
        }

        [Test]
        public void clears_calibre_ids_of_files_in_the_root_folder()
        {
            CreateService().Execute(new ClearCalibreIdsCommand(LibraryPath));

            Assert.That(_updated, Is.Not.Null);
            Assert.That(_updated.Select(x => x.Id), Is.EqualTo(new[] { 1 }), "Only files that had a Calibre id are written");
            Assert.That(_files.All(x => x.CalibreId == 0), Is.True);
            Assert.That(_rescans, Is.Empty);
            Assert.That(_idCache.Count, Is.Zero, "A later scan would bring the old ids back");
        }

        [Test]
        public void changed_library_clears_the_old_ids_and_then_rescans()
        {
            _rootFolder.IsCalibreLibrary = true;

            CreateService().Execute(new ClearCalibreIdsCommand(LibraryPath, libraryChanged: true));

            Assert.That(_files.All(x => x.CalibreId == 0), Is.True);
            Assert.That(_rescans.Single().Folders, Is.EqualTo(new[] { LibraryPath }));
            Assert.That(_idCache.Count, Is.Zero, "The rescan would bring the old ids back");
        }

        [Test]
        public void keeps_calibre_ids_when_calibre_was_switched_back_on()
        {
            _rootFolder.IsCalibreLibrary = true;

            CreateService().Execute(new ClearCalibreIdsCommand(LibraryPath));

            Assert.That(_updated, Is.Null);
            Assert.That(_files[0].CalibreId, Is.EqualTo(12));
            Assert.That(_rescans, Is.Empty);
        }
    }
}

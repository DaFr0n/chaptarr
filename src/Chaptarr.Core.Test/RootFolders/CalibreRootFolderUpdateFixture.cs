using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Chaptarr.Core.Test.Common;
using NLog;
using NUnit.Framework;
using NzbDrone.Common.Cache;
using NzbDrone.Common.Disk;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Books.Calibre;
using NzbDrone.Core.Datastore.Events;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MediaFiles.Commands;
using NzbDrone.Core.Messaging.Commands;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.RootFolders;
using static Chaptarr.Core.Test.Common.InterfaceProxy;

namespace Chaptarr.Core.Test.RootFolders
{
    // Changes the Calibre settings of a saved root folder, against a real database.
    [TestFixture]
    [NonParallelizable]
    public class CalibreRootFolderUpdateFixture
    {
        private static readonly string LibraryPath = @"C:\calibre".AsOsAgnostic();

        private static void SetCalibre(RootFolder root, bool calibre, string library, string host)
        {
            root.IsCalibreLibrary = calibre;
            root.CalibreSettings = calibre ? new CalibreSettings { Host = host, Library = library } : null;
        }

        private static (int Inside, int Outside, List<Command> Pushed) Change(bool postgres, bool before, bool after, string library = "books", string host = "localhost", bool diskFails = false)
        {
            (int, int, List<Command>) result = default;
            DualDatabaseFixture.Run(postgres, database =>
            {
                var events = Proxy<IEventAggregator>((_, _) => null);
                var roots = new RootFolderRepository(database, events);
                var files = new MediaFileRepository(database, events);
                var root = new RootFolder { Name = "Books", Path = LibraryPath, FolderType = FolderType.Ebook };
                SetCalibre(root, before, "books", "localhost");
                roots.Insert(root);
                BookFile File(string path) => files.Insert(new BookFile
                {
                    Path = path.AsOsAgnostic(), CalibreId = 12, Size = 1, Modified = DateTime.UtcNow, DateAdded = DateTime.UtcNow,
                    Quality = new QualityModel(), MediaInfo = new MediaInfoModel(), MediaType = "ebook"
                });
                var inside = File(@"C:\calibre\Test Writer\Sample Book (12)\Sample.epub");
                var outside = File(@"C:\calibre two\Test Writer\Sample Book (12)\Sample.epub");

                var pushed = new List<Command>();
                var service = new RootFolderService(roots, null,
                    Proxy<IDiskProvider>((m, _) => m.Name switch
                    {
                        nameof(IDiskProvider.GetAvailableSpace) => diskFails ? throw new IOException("Disk went away") : 1000L,
                        nameof(IDiskProvider.GetTotalSize) => 1000L,
                        _ => true
                    }),
                    Proxy<IManageCommandQueue>((_, a) =>
                    {
                        pushed.Add((Command)a[0]);
                        return null;
                    }),
                    LogManager.GetCurrentClassLogger());

                var changed = roots.Get(root.Id);
                SetCalibre(changed, after, library, host);
                if (diskFails) Assert.Catch(() => service.Update(changed));
                else service.Update(changed);

                Assert.That(roots.Get(root.Id).IsCalibreLibrary, Is.EqualTo(after));
                Assert.That(roots.Get(root.Id).CalibreSettings?.Library, Is.EqualTo(after ? library : null));
                result = (files.Get(inside.Id).CalibreId, files.Get(outside.Id).CalibreId, pushed);
            });
            return result;
        }

        [Test]
        public void turning_calibre_on_rescans_the_folder()
        {
            var result = Change(false, before: false, after: true);
            Assert.That(((RescanFoldersCommand)result.Pushed.Single()).Folders, Is.EqualTo(new[] { LibraryPath }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void turning_calibre_off_clears_only_this_folders_ids(bool postgres)
        {
            var result = Change(postgres, before: true, after: false);
            Assert.That((result.Inside, result.Outside), Is.EqualTo((0, 12)));
            Assert.That(result.Pushed, Is.Empty);
        }

        [TestCase(false, "other", "localhost")]
        [TestCase(true, "other", "localhost")]
        [TestCase(false, "books", "calibre.local")]
        public void another_library_or_server_clears_the_ids_with_the_change_and_rescans(bool postgres, string library, string host)
        {
            var result = Change(postgres, before: true, after: true, library, host);
            Assert.That((result.Inside, result.Outside), Is.EqualTo((0, 12)));
            Assert.That(result.Pushed.Single(), Is.TypeOf<RescanFoldersCommand>());
        }

        [Test]
        public void unchanged_library_keeps_its_ids()
        {
            var result = Change(false, before: true, after: true);
            Assert.That(result.Inside, Is.EqualTo(12));
            Assert.That(result.Pushed, Is.Empty);
        }

        [Test]
        public void failed_disk_details_do_not_skip_the_rescan()
        {
            var result = Change(false, before: true, after: true, library: "other", diskFails: true);
            Assert.That(result.Inside, Is.Zero);
            Assert.That(result.Pushed.Single(), Is.TypeOf<RescanFoldersCommand>());
        }

        [Test]
        public void changed_root_folder_forgets_cached_ids()
        {
            var cache = new CacheManager();
            var books = cache.GetCache<CalibreBook>(typeof(CalibreProxy));
            books.Set("Sample.epub", new CalibreBook { Id = 12 });
            var proxy = new CalibreProxy(null, null, null, null, null, null, cache, null, null, LogManager.GetCurrentClassLogger());

            proxy.Handle(new ModelEvent<RootFolder>(new RootFolder(), ModelAction.Updated));

            Assert.That(books.Count, Is.Zero, "The next scan would bring the old ids back");
        }
    }
}

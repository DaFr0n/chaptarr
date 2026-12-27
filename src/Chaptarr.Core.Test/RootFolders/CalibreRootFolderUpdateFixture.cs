using System.Collections.Generic;
using System.Linq;
using NLog;
using NUnit.Framework;
using NzbDrone.Common.Disk;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Books.Calibre;
using NzbDrone.Core.MediaFiles.Commands;
using NzbDrone.Core.Messaging.Commands;
using NzbDrone.Core.RootFolders;
using static Chaptarr.Core.Test.Common.InterfaceProxy;

namespace Chaptarr.Core.Test.RootFolders
{
    // Which follow-up work a changed Calibre setting on an existing root folder needs.
    [TestFixture]
    public class CalibreRootFolderUpdateFixture
    {
        private static readonly string LibraryPath = @"C:\calibre".AsOsAgnostic();

        private static RootFolder Root(bool calibre, string library = "books", string host = "localhost") => new()
        {
            Id = 1,
            Path = LibraryPath,
            FolderType = FolderType.Ebook,
            IsCalibreLibrary = calibre,
            CalibreSettings = calibre ? new CalibreSettings { Host = host, Library = library } : null
        };

        private static List<Command> Update(RootFolder before, RootFolder after)
        {
            var pushed = new List<Command>();
            var service = new RootFolderService(
                Proxy<IRootFolderRepository>((m, a) => m.Name == "Get" ? before : m.Name == "Update" ? after : throw new AssertionException(m.Name)),
                null,
                Proxy<IDiskProvider>((m, a) => m.ReturnType == typeof(bool) ? true : (object)1000L),
                Proxy<IManageCommandQueue>((m, a) =>
                {
                    pushed.Add((Command)a[0]);
                    return null;
                }),
                LogManager.GetCurrentClassLogger());
            service.Update(after);
            return pushed;
        }

        [Test]
        public void turning_calibre_on_rescans_the_folder()
        {
            var command = (RescanFoldersCommand)Update(Root(false), Root(true)).Single();
            Assert.That(command.Folders, Is.EqualTo(new[] { LibraryPath }));
        }

        [Test]
        public void turning_calibre_off_clears_the_ids()
        {
            var command = (ClearCalibreIdsCommand)Update(Root(true), Root(false)).Single();
            Assert.That((command.RootFolderPath, command.LibraryChanged), Is.EqualTo((LibraryPath, false)));
        }

        [Test]
        public void another_library_clears_the_ids_that_belong_to_the_old_one()
        {
            var command = (ClearCalibreIdsCommand)Update(Root(true), Root(true, library: "other")).Single();
            Assert.That((command.RootFolderPath, command.LibraryChanged), Is.EqualTo((LibraryPath, true)));
        }

        [Test]
        public void a_new_address_for_the_same_library_keeps_the_ids()
        {
            Assert.That(Update(Root(true), Root(true, host: "calibre.local")), Is.Empty);
        }
    }
}

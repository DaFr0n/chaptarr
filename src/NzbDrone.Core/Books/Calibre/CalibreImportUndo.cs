namespace NzbDrone.Core.Books.Calibre
{
    // What one import changed in a Calibre library, so a failed import can be undone
    // instead of leaving a half-added or orphaned Calibre entry behind.
    public class CalibreImportUndo
    {
        public CalibreSettings Settings { get; set; }
        public int CalibreId { get; set; }

        // The import created this Calibre book; undoing deletes the whole book.
        public bool CreatedBook { get; set; }

        // Upper-case format the import added to an existing book; null when that format
        // already existed (Calibre replaced it in place, so it must not be removed).
        public string AddedFormat { get; set; }

        public string SourcePath { get; set; }
        public string StoredPath { get; set; }
        public bool SourceDeleted { get; set; }
    }
}

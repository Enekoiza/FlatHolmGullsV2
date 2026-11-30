namespace Api.Common;

public static class RequestLimits
{
    // Kestrel's process-wide MaxRequestBodySize applies to every route, so it has to be sized
    // for the largest *non*-multipart body the API accepts, not the largest upload: the biggest
    // is a news item body (NewsBodyLimits.MaxBodyLength, ~400 KB as UTF-8 JSON). The multipart
    // routes opt back up to MultipartBodyBytes via endpoint metadata.
    public const long MaxJsonBodyBytes = 4 * 1024 * 1024;

    // Admin-only spreadsheet imports aren't sized against PhotoUploadOptions (they're not photos)
    // and there's no existing max-import-file-size setting to reuse — these routes are behind
    // authentication, so a generous flat ceiling (rather than a tight one) is the right tradeoff.
    // Because this ceiling is not derived from Upload:*, any route using it (or any other
    // non-Upload-derived ceiling) must also carry a RequestFormLimitsAttribute with the same
    // value — RequestSizeLimitAttribute alone only raises Kestrel's transport limit, not the
    // multipart parser's, which reads its own limit from the process-wide FormOptions.
    public const long MaxImportFileBytes = 20 * 1024 * 1024;

    // One more file's worth of headroom than MaxFileCount allows, to cover multipart part
    // headers and the non-file form fields. Kept in one place because Program.cs (FormOptions)
    // and the multipart endpoints' size metadata must agree exactly.
    public static long MultipartBodyBytes(int maxFileCount, long maxFileSizeBytes) =>
        (maxFileCount + 1) * maxFileSizeBytes;

    // A batch is bounded by its photos' combined size; the headroom covers the "Birds" field (50
    // gulls with full-length notes stay well under it), the other fields and the part headers.
    public static long BatchBodyBytes(long maxBatchSizeBytes) => maxBatchSizeBytes + BatchHeadroomBytes;

    private const long BatchHeadroomBytes = 5 * 1024 * 1024;
}

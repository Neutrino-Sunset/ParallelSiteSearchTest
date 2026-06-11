using System.Diagnostics;
using System.Security;
using PnP.Core.Model.SharePoint;
using PnP.Core.QueryModel;
using PnP.Core.Services;

namespace ParallelSiteSearchTest;

/// <summary>
/// Locates documents by Sapiens document ID across one or more SharePoint DL sites.
/// </summary>
public class DocumentLocatorService
{
   private const int LibrarySearchBatchSize = 50;
   private const string UnderwritingDocumentContentTypeName = "Underwriting Document";
   private readonly IPnPContextFactory pnpContextFactory;
   private readonly IAuthenticationProvider authenticationProvider;

   public DocumentLocatorService(
       IPnPContextFactory pnpContextFactory,
       IAuthenticationProvider authenticationProvider)
   {
      this.pnpContextFactory = pnpContextFactory;
      this.authenticationProvider = authenticationProvider;
   }

   /// <summary>
   /// Searches each of the supplied DL site URLs for a document by its Sapiens document ID,
   /// stopping as soon as a match is found (document IDs are globally unique by contract).
   /// Returns a <see cref="DocumentLocation"/> indicating exactly which site and path the document
   /// lives on.  Throws 404 if not found on any site, 400 if duplicates exist within a site.
   /// </summary>
   public async Task FindByDocIdAsync(IEnumerable<Uri> siteUrls, string docId)
   {
      int siteNumber = 0;

      foreach (Uri siteUrl in siteUrls)
      {
         siteNumber++;
         Stopwatch siteStopwatch = Stopwatch.StartNew();

         Console.WriteLine();
         Console.WriteLine($"[{siteNumber}] Processing {siteUrl}");

         Stopwatch contextStopwatch = Stopwatch.StartNew();
         using PnPContext dlCtx = await pnpContextFactory.CreateAsync(siteUrl, authenticationProvider);
         contextStopwatch.Stop();
         Console.WriteLine($"[{siteNumber}] PnP context initialized in {FormatElapsed(contextStopwatch.Elapsed)}.");

         Stopwatch searchStopwatch = Stopwatch.StartNew();
         List<string> sitePaths = await SearchSiteAsync(dlCtx, docId);
         searchStopwatch.Stop();
         siteStopwatch.Stop();

         Console.WriteLine($"[{siteNumber}] Search completed in {FormatElapsed(searchStopwatch.Elapsed)}.");
         Console.WriteLine($"[{siteNumber}] Site completed in {FormatElapsed(siteStopwatch.Elapsed)} with {sitePaths.Count} match(es).");

         if (sitePaths.Count == 0)
         {
            continue;
         }
      }
   }

   private async Task<List<string>> SearchSiteAsync(PnPContext dlCtx, string docId)
   {
      await dlCtx.Web.LoadAsync(w => w.Lists.QueryProperties(
          l => l.Title,
          l => l.Hidden,
          l => l.TemplateType,
          l => l.ContentTypes.QueryProperties(ct => ct.Name)));
      IList[] documentLibraries = dlCtx.Web.Lists.AsRequested()
          .Where(IsCandidateDocumentLibrary)
          .ToArray();

      string escapedDocId = SecurityElement.Escape(docId);
      var matches = new List<string>();

      foreach (IList[] libraryBatch in documentLibraries.Chunk(LibrarySearchBatchSize))
      {
         Batch batch = dlCtx.NewBatch();

         foreach (IList documentLibrary in libraryBatch)
         {
            documentLibrary.Items.Clear();
            await documentLibrary.LoadItemsByCamlQueryBatchAsync(batch,
                new CamlQueryOptions
                {
                   ViewXml = $@"
                            <View Scope='RecursiveAll'>
                                <ViewFields>
                                    <FieldRef Name='FileRef' />
                                    <FieldRef Name='FileLeafRef' />
                                    <FieldRef Name='TMTTUWSapiensDocId' />
                                </ViewFields>
                                <Query>
                                    <Where>
                                        <Eq>
                                            <FieldRef Name='TMTTUWSapiensDocId' />
                                            <Value Type='Text'>{escapedDocId}</Value>
                                        </Eq>
                                    </Where>
                                </Query>
                            </View>"
                });
         }

         await dlCtx.ExecuteAsync(batch);

         foreach (IList documentLibrary in libraryBatch)
         {
            foreach (IListItem item in documentLibrary.Items.AsRequested())
            {
               string itemFileRef = item["FileRef"] as string;
               matches.Add(itemFileRef);
            }
         }
      }

      return matches;
   }

   private static bool IsCandidateDocumentLibrary(IList list)
   {
      if (list.Hidden || list.TemplateType != ListTemplateType.DocumentLibrary)
      {
         return false;
      }

      return list.ContentTypes.AsRequested()
          .Any(contentType => string.Equals(
              contentType.Name,
              UnderwritingDocumentContentTypeName,
              StringComparison.OrdinalIgnoreCase));
   }

   private static string FormatElapsed(TimeSpan elapsed)
   {
      return $"{elapsed.TotalSeconds:N3}s";
   }

   public sealed record DocumentLocation(Uri SiteUri, string ServerRelativePath, string Title);
}

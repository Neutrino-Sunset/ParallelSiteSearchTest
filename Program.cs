using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using PnP.Core.Auth;
using PnP.Core.Services;

namespace ParallelSiteSearchTest;

internal class Program
{
   private const string RedirectUri = "http://localhost";

   private static async Task<int> Main(string[] args)
   {
      if (args.Length < 4)
      {
         Console.WriteLine("Usage: dotnet run -- <tenant-id> <client-id> <doc-id> <site-url> [site-url...]");
         return 1;
      }

      string tenantId = args[0];
      string clientId = args[1];
      string docId = args[2];
      Uri[] siteUrls = args
          .Skip(3)
          .Select(siteUrl => new Uri(siteUrl, UriKind.Absolute))
          .ToArray();

      await using ServiceProvider serviceProvider = BuildServiceProvider(tenantId, clientId);
      DocumentLocatorService locatorService = serviceProvider.GetRequiredService<DocumentLocatorService>();
      IAuthenticationProvider authenticationProvider = serviceProvider.GetRequiredService<IAuthenticationProvider>();

      Console.WriteLine("Authenticating before timed processing starts.");
      await authenticationProvider.GetAccessTokenAsync(siteUrls[0]);
      Console.WriteLine("Authentication complete.");
      Console.WriteLine();

      Stopwatch stopwatch = Stopwatch.StartNew();
      Console.WriteLine($"Starting search for document ID '{docId}' across {siteUrls.Length} site(s).");

      await locatorService.FindByDocIdAsync(siteUrls, docId);

      stopwatch.Stop();
      Console.WriteLine($"Finished processing in {FormatElapsed(stopwatch.Elapsed)}.");
      return 0;
   }

   private static ServiceProvider BuildServiceProvider(string tenantId, string clientId)
   {
      var services = new ServiceCollection();

      services.AddPnPCore();
      services.AddPnPContextFactory();
      services.AddSingleton<IAuthenticationProvider>(_ =>
          new DeviceCodeAuthenticationProvider(
              clientId,
              tenantId,
              new Uri(RedirectUri),
              notification => Console.WriteLine(notification.Message)));
      services.AddSingleton<DocumentLocatorService>();

      return services.BuildServiceProvider();
   }

   private static string FormatElapsed(TimeSpan elapsed)
   {
      return $"{elapsed.TotalSeconds:N3}s";
   }
}

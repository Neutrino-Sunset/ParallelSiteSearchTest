# Parallel Site Search Test

A simple .NET console harness for testing the throughput and performance of searching for a document across a series of SharePoint Online sites.

The harness uses PnP Core SDK with device-code authentication. It searches each supplied SharePoint site URL for a Sapiens document ID in document libraries that have the `Underwriting Document` content type.

## Prerequisites

- .NET 8 SDK
- An Entra ID app registration that can authenticate with device code flow
- SharePoint permissions for the sites being searched

## Usage

```powershell
dotnet run -- "<tenant-id>" "<client-id>" "<doc-id>" "<site-url>" ["<site-url>" ...]
```

Example:

```powershell
dotnet run -- "1c074e89-8be7-4169-8000-50c1d5934f58" `
  "e81d24e8-db94-438f-bd55-660d61291ee2" `
  "ABC123456" `
  "https://neutrinosunsethotmail.sharepoint.com/sites/SPO-TMG-TT-Underwriting_Dev-Spoke-02"
```

When prompted, follow the device-code sign-in instructions printed in the console.

The program authenticates before starting the processing stopwatch, so manual sign-in time is not included in the reported throughput timings.

## Build

```powershell
dotnet build
```

## Notes

- The first argument is the tenant ID.
- The second argument is the app registration client ID.
- The third argument is the document ID to search for.
- Every remaining argument must be an absolute SharePoint site URL.
- Authentication is configured in `Program.cs`.
- PnP contexts are created in `DocumentLocatorService.FindByDocIdAsync`.

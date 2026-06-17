# Azure Functions — Image Thumbnail Generator

A serverless C# Azure Function that automatically generates a thumbnail whenever an image is uploaded to Blob Storage. Built on the **.NET 9 isolated worker model** using a **Blob Trigger** for input and a **Blob Output Binding** for output.

---

## Architecture

The whole pipeline is event-driven — no servers to manage, no polling. Dropping a file into one container triggers the function, which writes a resized copy into another.

```mermaid
flowchart LR
    A[("Blob Storage<br/>imageinput")] -->|Blob Trigger| B["Azure Function<br/>(C#, .NET 9 isolated)"]
    B -->|Output Binding| C[("Blob Storage<br/>imageoutput")]
```

| Step | What happens |
|------|--------------|
| **1** | A user uploads an image to the `imageinput` blob container. The blob trigger fires and invokes the function. |
| **2** | The Azure Function (C#) loads the image with ImageSharp and resizes it to a 100×100 thumbnail. |
| **3** | The function's output binding writes the thumbnail to a separate `imageoutput` container as `thumbnail-{name}`. |

---

## Tech Stack

- **.NET 9** (`net9.0`)
- **Azure Functions v4**, **isolated worker model** (`Microsoft.Azure.Functions.Worker`)
- **Azure Blob Storage** (trigger + output binding via `Microsoft.Azure.Functions.Worker.Extensions.Storage.Blobs`)
- **SixLabors.ImageSharp 3.1.1** for image processing
- **Azure Functions Core Tools** (`func`) for local development

---

## Project Structure

```
Azure_functions/
├── BlobTriggerCSharp.cs     # The function: blob trigger + resize + blob output
├── Program.cs               # Isolated worker host bootstrap
├── host.json                # Function host configuration
├── local.settings.json      # Local secrets / connection strings (NOT committed)
├── Azure_functions.csproj   # Project + package references
└── README.md
```

---

## How It Works

The function is a single class with one method decorated with `[Function]`. The isolated worker SDK discovers it at build time and registers it with the host.

```csharp
[Function("BlobTriggerCSharp")]
[BlobOutput("imageoutput/thumbnail-{name}", Connection = "demoaccount02_STORAGE")]
public byte[] Run(
    [BlobTrigger("imageinput/{name}", Connection = "demoaccount02_STORAGE")] byte[] inputBlob,
    string name)
{
    using var image = Image.Load(inputBlob);
    image.Mutate(x => x.Resize(new ResizeOptions
    {
        Size = new Size(100, 100),
        Mode = ResizeMode.Crop
    }));

    using var ms = new MemoryStream();
    image.SaveAsPng(ms);
    return ms.ToArray();
}
```

- **`[BlobTrigger("imageinput/{name}", ...)]`** — fires whenever a blob lands in the `imageinput` container. The `{name}` token captures the file name.
- **`[BlobOutput("imageoutput/thumbnail-{name}", ...)]`** — the method's return value (`byte[]`) is written to the `imageoutput` container, prefixed with `thumbnail-`.
- **`Connection = "demoaccount02_STORAGE"`** — names the app setting that holds the storage connection string (defined in `local.settings.json` locally, in app settings when deployed).
- **`ResizeMode.Crop`** — fills the 100×100 box and crops the overflow, so the thumbnail is exactly square.

---

## Prerequisites

- [.NET 9 SDK](https://dotnet.microsoft.com/download)
- [Azure Functions Core Tools v4](https://learn.microsoft.com/azure/azure-functions/functions-run-local)
- An Azure Storage account (or [Azurite](https://learn.microsoft.com/azure/storage/common/storage-use-azurite) for fully local development)
- Two blob containers: `imageinput` and `imageoutput`

---

## Local Setup

1. **Clone the repo**

   ```bash
   git clone <your-repo-url>
   cd Azure_functions
   ```

2. **Create `local.settings.json`** in the project root (this file is gitignored and must not be committed):

   ```json
   {
     "IsEncrypted": false,
     "Values": {
       "AzureWebJobsStorage": "UseDevelopmentStorage=true",
       "FUNCTIONS_WORKER_RUNTIME": "dotnet-isolated",
       "demoaccount02_STORAGE": "<your-storage-connection-string>"
     }
   }
   ```

   Replace `<your-storage-connection-string>` with the connection string from your storage account (Azure portal → Storage account → **Access keys**), or use `UseDevelopmentStorage=true` if you're running Azurite.

3. **Create the containers** `imageinput` and `imageoutput` in your storage account (via Azure Storage Explorer, the portal, or Azurite).

4. **Build and run**

   ```bash
   dotnet build
   func start
   ```

   On success you should see the function registered:

   ```
   Functions:
           BlobTriggerCSharp: blobTrigger
   ```

5. **Test it** — upload any image to the `imageinput` container. Within a few seconds a `thumbnail-<filename>` blob appears in `imageoutput`, and the function logs the upload.

---

## Deployment

Deploy with the Azure Functions Core Tools or the VS Code Azure extension:

```bash
func azure functionapp publish <your-function-app-name>
```

After deploying, set the `demoaccount02_STORAGE` connection string in the Function App's **Configuration → Application settings** in the Azure portal (the local file is not uploaded).

---

## Notes & Gotchas

A few things that are easy to trip over and how they were resolved here:

- **Isolated vs. in-process model.** On .NET 9 you must use the **isolated worker** model. It uses `[Function]` (not `[FunctionName]`) and the `Microsoft.Azure.Functions.Worker.*` packages. Mixing in-process attributes (`Microsoft.Azure.WebJobs`, `[FunctionName]`) with an isolated project compiles fine but produces **"No job functions found"** at runtime, because the isolated host never discovers the in-process attributes.

- **ImageSharp licensing.** ImageSharp **4.0.0+** enforces a build-time license key for direct dependencies. This project pins **3.1.1**, which works on modern .NET without a key. If you upgrade to 4.x you'll need a license (a free community license may apply — see [licensing.sixlabors.com](https://licensing.sixlabors.com)).

- **Output binding instead of a writable stream.** The isolated model doesn't support the old writable-`Stream` output parameter. The thumbnail is returned as a `byte[]` and routed to the output container via the `[BlobOutput]` return-value attribute.

- **Container names must match.** The trigger/output paths (`imageinput`, `imageoutput`) must match the actual container names in your storage account exactly.

---

## License

Add your chosen license here (e.g. MIT). Note that **SixLabors.ImageSharp** is distributed under the Six Labors Split License — review its terms for your use case.

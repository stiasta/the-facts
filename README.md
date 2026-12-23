# The Facts

A small MCP server for source-backed, date-aware facts. The server exposes a stable tool surface while categories and records live in versioned JSON files.

## Initial design

The MCP flow is:

1. `list_categories` to discover available categories.
2. `detail_category` to inspect one or more category definitions, payload fields, and supported filters.
3. `get_fact` to fetch records, optionally filtering on one or more values such as years.

Every record carries its effective period and source. Category IDs are stable machine-readable identifiers; years are record filters, not separate categories.

Monetary values use a shared object shape: `{ "amount": <number>, "currency": "<ISO 4217 code>" }`. A nullable monetary field is `null` when the source provides no value.

## Data source

For local development, the server reads the checked-in `facts` directory. To load facts from a GitHub repository, set `FACTS_REPOSITORY_URL` to the raw-content URL of its `facts` directory, for example:

```text
https://raw.githubusercontent.com/OWNER/REPOSITORY/main/facts/
```

The repository root must contain `catalog.json`; category definitions point to their JSON record files. The server does not silently fall back to local data when a configured GitHub source fails.

The G history is sourced from [NAV's historical overview](https://www.nav.no/grunnbelopet), which currently lists adjustments back to 1967. Rebuild that dataset from the page with `python scripts\import_nav_grunnbelop.py`.

The historical bracket-tax (`trinnskatt`) category covers the tax years 2016 onward, including regional rate exceptions published by Skatteetaten. Rebuild it with `python scripts\import_trinnskatt.py`. It is only one component of personal income tax and is not a tax calculator.

The foreign-travel meal allowance category includes sourced schedule periods for 2002–2005, 2009–2015, and 2016–2019. It does not fill the gaps for 2006–2008 or infer missing years. Rebuild the available records with `python scripts\import_travel_diet_rates.py`.

## Run

Requires the .NET 11 SDK.

```powershell
dotnet run --project src\TheFacts.McpServer\TheFacts.McpServer.csproj
```

Set `FACTS_REPOSITORY_URL` before launching to use a remote GitHub data repository.

## Deploy to Azure

The server defaults to MCP over stdio for local use. The container image selects
the Streamable HTTP transport and serves the MCP endpoint at `/mcp`.

The GitHub Actions workflow tests the server, deploys the Azure Container App,
and publishes the static site to GitHub Pages when the repository's default
branch is updated. `infra/main.bicep` provisions the Container App, Azure
Container Registry, Log Analytics workspace, and workspace-based Application
Insights resource.

In repository **Settings → Pages**, choose **GitHub Actions** as the publishing
source. Configure these GitHub repository variables:

| Variable | Value |
| --- | --- |
| `AZURE_CLIENT_ID` | Client ID of an Entra application or user-assigned identity configured for GitHub OIDC |
| `AZURE_TENANT_ID` | Entra tenant ID |
| `AZURE_SUBSCRIPTION_ID` | Azure subscription ID |
| `AZURE_RESOURCE_GROUP` | Existing resource group name |
| `AZURE_LOCATION` | Azure region, for example `norwayeast` |
| `AZURE_APP_NAME` | Container App name, for example `the-facts` |

Create the resource group once. Configure an Entra federated identity
credential for GitHub Actions with issuer
`https://token.actions.githubusercontent.com`, audience
`api://AzureADTokenExchange`, and subject
`repo:OWNER/REPOSITORY:ref:refs/heads/DEFAULT_BRANCH`. Grant that identity
Contributor and User Access Administrator on the resource group. The workflow
uses OIDC, so no Azure client secret is needed or should be pasted into chat.
Push to the default branch or manually run the workflow from that branch to
deploy both services.

The site has a crawlable HTML page per fact category, with source-backed record
previews, canonical URLs, Dataset structured data, `robots.txt`, and an XML
sitemap. Agent consumers also get `/agent/`, `/agent.md`, per-category Markdown,
and `/llms.txt`; the latter is a supplementary convention, not a substitute for
indexable HTML. The interactive page uses the MCP Streamable HTTP endpoint.
Azure CORS is restricted to the repository owner's `https://OWNER.github.io`
origin.

Browser telemetry is sent directly to the provisioned Application Insights
resource. It records page views and `fact_query` events (category, number of
filters, and result counts), but not filter names or values. The SDK is
configured not to use cookies or browser storage, so the site does not show a
cookie banner. The Application Insights connection string is included in the
public website bundle and is an ingestion identifier, not a secret.

To inspect usage in Application Insights Logs:

```kusto
pageViews
| summarize views = count() by name
| order by views desc
```

```kusto
customEvents
| where name == "fact_query"
| summarize queries = count(), records = sum(todouble(customMeasurements.result_count)) by category = tostring(customDimensions.category_id)
| order by queries desc
```

For local website development, run the server with HTTP transport in one
PowerShell terminal:

```powershell
$env:MCP_TRANSPORT = "http"
$env:ASPNETCORE_URLS = "http://localhost:5000"
$env:CORS_ALLOWED_ORIGINS = "http://localhost:5173"
dotnet run --project src\TheFacts.McpServer\TheFacts.McpServer.csproj
```

Then run the static site in another terminal:

```powershell
cd site
pnpm install --frozen-lockfile
$env:VITE_MCP_ENDPOINT = "http://localhost:5000/mcp"
pnpm dev
```

Check frontend types with `pnpm check`. The production site build also
prerenders pages by querying the MCP server and therefore requires
`MCP_SERVER_URL`, `SITE_URL`, `SITE_BASE_PATH`, and `VITE_MCP_ENDPOINT`.
Set `VITE_APPINSIGHTS_CONNECTION_STRING` to enable browser telemetry.

To create the resource group and provision infrastructure manually, run:

```powershell
az group create --name <resource-group> --location <azure-region>
az deployment group create --resource-group <resource-group> --template-file infra\main.bicep --parameters appName=the-facts location=<azure-region> websiteOrigin=https://<owner>.github.io
```

The deployment outputs include the app URL and the registry details.

## Test

Run the server tests and collect a Cobertura coverage report with:

```powershell
dotnet test tests\TheFacts.McpServer.Tests\TheFacts.McpServer.Tests.csproj --collect:"XPlat Code Coverage"
```

## License

The MCP server code is licensed under the PolyForm Noncommercial License 1.0.0; see `LICENSE`. Commercial use requires separate permission from the rights holder. This is a source-available license, not an OSI-approved open-source license.

Fact records in `facts` have source-specific reuse terms that are separate from the code license. See [facts/README.md](facts/README.md); PolyForm does not replace or override upstream data licenses.

import { mkdir, readFile, readdir, writeFile } from "node:fs/promises";
import path from "node:path";
import { Client, StreamableHTTPClientTransport } from "@modelcontextprotocol/client";

const serverUrl = process.env.MCP_SERVER_URL;
const siteUrl = process.env.SITE_URL?.replace(/\/+$/, "");
const homeUrl = siteUrl ? `${siteUrl}/` : undefined;
const basePath = normalizeBasePath(process.env.SITE_BASE_PATH ?? "/");
const outputDirectory = path.resolve("dist");
let cssPath;
let pageviewScript;

if (!serverUrl || !siteUrl) {
  throw new Error("MCP_SERVER_URL and SITE_URL are required to prerender the searchable fact pages.");
}

const client = new Client({ name: "the-facts-site-build", version: "1.0.0" });
await client.connect(new StreamableHTTPClientTransport(new URL(serverUrl)));

try {
  const categories = await callTool("list_categories", {});
  const categoryData = [];

  for (const category of categories) {
    if (!/^[a-z0-9][a-z0-9.-]*$/.test(category.id)) {
      throw new Error(`The MCP server returned an invalid category ID: '${category.id}'.`);
    }

    const [details] = await callTool("detail_category", { categoryIds: [category.id] });
    if (!details) {
      throw new Error(`The MCP server returned no details for category '${category.id}'.`);
    }

    const [query] = await callTool("get_fact", {
      categoryIds: [category.id],
      limit: 100,
    });
    if (!query) {
      throw new Error(`The MCP server returned no records for category '${category.id}'.`);
    }

    categoryData.push({ category: details, query });
  }

  await writeHomePage(categories);
  await writeAgentPages(categoryData);
  for (const item of categoryData) {
    await writeCategoryPages(item);
  }
  await writePrivacyPage();
  await writeSitemap(categories);
} finally {
  await client.close();
}

async function callTool(name, args) {
  const result = await client.callTool({ name, arguments: args });
  if (result.isError) {
    throw new Error(`The MCP server reported an error while running ${name}.`);
  }

  const text = result.content
    .filter((item) => item.type === "text")
    .map((item) => item.text)
    .join("\n");
  if (!text) {
    throw new Error(`The MCP server returned no data for ${name}.`);
  }

  return JSON.parse(text);
}

async function writeHomePage(categories) {
  const indexPath = path.join(outputDirectory, "index.html");
  const html = await readFile(indexPath, "utf8");
  const options = categories
    .map((category) => `<option value="${escapeHtml(category.id)}">${escapeHtml(category.name)}</option>`)
    .join("\n              ");
  const cards = categories
    .map((category) => `
      <article class="category-card">
        <h3><a href="${basePath}facts/${encodeURIComponent(category.id)}/">${escapeHtml(category.name)}</a></h3>
        <p>${escapeHtml(category.description)}</p>
        <span class="category-id">${escapeHtml(category.id)}</span>
      </article>`)
    .join("");
  const catalogJson = JSON.stringify(categories).replaceAll("<", "\\u003c");

  const output = html
    .replaceAll("__SITE_URL__", escapeHtml(homeUrl))
    .replaceAll("__BASE_PATH__", basePath)
    .replaceAll("__REPOSITORY__", process.env.GITHUB_REPOSITORY ?? "OWNER/REPOSITORY")
    .replace("__CATEGORY_OPTIONS__", options)
    .replace("__CATEGORY_CARDS__", cards)
    .replace("__CATALOG_JSON__", catalogJson);
  await writeFile(indexPath, output);
}

async function writeAgentPages(categoryData) {
  const categoryLinks = categoryData
    .map(({ category }) => `- [${category.name}](${siteUrl}/facts/${encodeURIComponent(category.id)}/) — ${category.description}`)
    .join("\n");
  const llmsText = `# The Facts\n\n> Source-backed Norwegian reference facts with effective dates and provenance.\n\nThis site publishes static, crawlable category pages and an interactive browser client for the Model Context Protocol (MCP) server.\n\n## Human and agent pages\n\n- [Explore facts](${homeUrl})\n- [Plain-language agent view](${siteUrl}/agent/)\n- [Machine-readable agent guide](${siteUrl}/agent.md)\n\n## Available fact categories\n\n${categoryLinks}\n\n## Query the MCP server\n\nEndpoint: ${serverUrl}\n\nUse the \`list_categories\`, \`detail_category\`, and \`get_fact\` tools. Call \`detail_category\` before \`get_fact\` to discover fields and supported filters. Each result includes effective dates and source provenance. Results are limited to 500 records per category per call; refine with the category's supported filters when needed.\n`;
  await writeFile(path.join(outputDirectory, "llms.txt"), llmsText);

  const agentMarkdown = [
    "# The Facts: source-backed Norwegian reference data",
    "",
    "Browse public schedules with effective dates, declared coverage, and source provenance. These pages are generated from the same MCP server used by the interactive website.",
    "",
    "## Categories",
    "",
    ...categoryData.map(({ category, query }) => [
      `### ${category.name}`,
      "",
      category.description,
      "",
      `Category ID: \`${category.id}\``,
      `Records shown: ${query.records.length} of ${query.totalMatches}${query.truncated ? " (sample; query the MCP server for more)" : ""}.`,
      `HTML: ${siteUrl}/facts/${encodeURIComponent(category.id)}/`,
      `Markdown: ${siteUrl}/facts/${encodeURIComponent(category.id)}.md`,
      "",
    ]).flat(),
    "## MCP",
    "",
    `Endpoint: ${serverUrl}`,
    "",
    "Discover categories with `list_categories`, inspect fields and filters with `detail_category`, then fetch records with `get_fact`. Do not infer missing dates, values, or applicability from gaps in a series.",
    "",
  ].join("\n");

  const agentHtml = `<!doctype html>
<html lang="en">
  <head>
    <meta charset="utf-8">
    <meta name="viewport" content="width=device-width, initial-scale=1">
    <title>Agent guide to The Facts | The Facts</title>
    <meta name="description" content="Plain-language, crawlable guide to source-backed Norwegian fact categories and the MCP tools that query them.">
    <link rel="canonical" href="${siteUrl}/agent/">
    <link rel="stylesheet" href="${await stylesheetPath()}">
    <script type="module" src="${await pageviewScriptPath()}"></script>
  </head>
  <body>
    <main class="agent-page">
      <p class="eyebrow">Agent view</p>
      <h1>Source-backed Norwegian facts</h1>
      <p>This page and its linked Markdown files are static text generated from the same MCP server as the interactive browser view.</p>
      <p><a href="${basePath}">Open the human-friendly explorer</a> · <a href="${basePath}agent.md">Read this guide as Markdown</a></p>
      <h2>Available categories</h2>
      ${categoryData.map(({ category, query }) => `
        <article class="category-card">
          <h3><a href="${basePath}facts/${encodeURIComponent(category.id)}/">${escapeHtml(category.name)}</a></h3>
          <p>${escapeHtml(category.description)}</p>
          <p>${query.records.length} of ${query.totalMatches} records shown${query.truncated ? " (preview)" : ""} · <a href="${basePath}facts/${encodeURIComponent(category.id)}.md">Markdown data</a></p>
        </article>`).join("")}
      <h2>Use the MCP server</h2>
      <p>Endpoint: <code>${escapeHtml(serverUrl)}</code></p>
      <p>Call <code>list_categories</code>, then <code>detail_category</code> to inspect supported filters, then <code>get_fact</code>. Every record carries its effective period and source. Missing periods are not inferred.</p>
      <p><a href="${basePath}llms.txt">llms.txt index</a></p>
    </main>
  </body>
</html>`;

  await mkdir(path.join(outputDirectory, "agent"), { recursive: true });
  await writeFile(path.join(outputDirectory, "agent", "index.html"), agentHtml);
  await writeFile(path.join(outputDirectory, "agent.md"), agentMarkdown);
  await writeFile(path.join(outputDirectory, "llms.txt"), llmsText);
}

async function writeCategoryPages({ category, query }) {
  const categoryUrl = `${siteUrl}/facts/${encodeURIComponent(category.id)}/`;
  const recordsHtml = query.records.map((record) => `
      <article class="record">
        <h3>${escapeHtml(record.validFrom)}${record.validTo ? ` to ${escapeHtml(record.validTo)}` : " onward"}</h3>
        <p>${Object.entries(record.dimensions).map(([key, value]) => `${escapeHtml(key)}: ${escapeHtml(value)}`).join(" · ")}</p>
        <pre>${escapeHtml(JSON.stringify(record.data, null, 2))}</pre>
        <p>${escapeHtml(record.source.publisher)} · verified ${escapeHtml(record.source.verifiedOn)} · license ${escapeHtml(record.source.licenseStatus)} ·
          <a href="${escapeHtml(getHttpsUrl(record.source.url))}" rel="noopener noreferrer">Source</a>
        </p>
      </article>`).join("");
  const shownNote = query.truncated
    ? `<p>Showing ${query.records.length} of ${query.totalMatches} matching records. Use the <a href="${basePath}">interactive explorer</a> or MCP endpoint for other filters and records.</p>`
    : `<p>${query.totalMatches} matching records are available. Use the <a href="${basePath}">interactive explorer</a> to filter the complete dataset.</p>`;
  const schema = JSON.stringify({
    "@context": "https://schema.org",
    "@type": "Dataset",
    name: category.name,
    description: category.description,
    url: categoryUrl,
    inLanguage: "en",
    keywords: category.filters.map((filter) => filter.name),
    variableMeasured: category.fields.map((field) => field.name),
    isAccessibleForFree: true,
  }).replaceAll("<", "\\u003c");

  const html = `<!doctype html>
<html lang="en">
  <head>
    <meta charset="utf-8">
    <meta name="viewport" content="width=device-width, initial-scale=1">
    <title>${escapeHtml(category.name)}: coverage and source-backed records | The Facts</title>
    <meta name="description" content="${escapeHtml(category.description)}">
    <link rel="canonical" href="${escapeHtml(categoryUrl)}">
    <meta property="og:type" content="article">
    <meta property="og:title" content="${escapeHtml(category.name)} | The Facts">
    <meta property="og:description" content="${escapeHtml(category.description)}">
    <meta property="og:url" content="${escapeHtml(categoryUrl)}">
    <link rel="stylesheet" href="${await stylesheetPath()}">
    <script type="application/ld+json">${schema}</script>
    <script type="module" src="${await pageviewScriptPath()}"></script>
  </head>
  <body>
    <main class="agent-page">
      <p class="eyebrow">${escapeHtml(category.country)} · ${escapeHtml(category.id)}</p>
      <h1>${escapeHtml(category.name)}</h1>
      <p>${escapeHtml(category.description)}</p>
      <p><a href="${basePath}">Open the interactive fact explorer</a> · <a href="${basePath}facts/${encodeURIComponent(category.id)}.md">Read Markdown</a> · <a href="${basePath}agent/">Agent guide</a></p>
      <h2>Fields</h2>
      <dl>${category.fields.map((field) => `<dt>${escapeHtml(field.name)}${field.unit ? ` (${escapeHtml(field.unit)})` : ""}</dt><dd>${escapeHtml(field.description)}${field.nullable ? " Nullable." : ""}</dd>`).join("")}</dl>
      <h2>Supported filters</h2>
      <ul>${category.filters.map((filter) => `<li><code>${escapeHtml(filter.name)}</code>: ${escapeHtml(filter.description)}</li>`).join("")}</ul>
      <h2>Source-backed records</h2>
      ${shownNote}
      ${recordsHtml || "<p>No records are currently available.</p>"}
    </main>
  </body>
</html>`;

  const factsDirectory = path.join(outputDirectory, "facts");
  await mkdir(path.join(factsDirectory, category.id), { recursive: true });
  await writeFile(path.join(factsDirectory, category.id, "index.html"), html);

  const markdown = [
    `# ${category.name}`,
    "",
    category.description,
    "",
    `Category ID: \`${category.id}\``,
    `Country: ${category.country}`,
    `HTML: ${categoryUrl}`,
    `Records shown: ${query.records.length} of ${query.totalMatches}${query.truncated ? " (preview; use MCP filters for additional records)" : ""}.`,
    "",
    "## Fields",
    "",
    ...category.fields.map((field) => `- **${field.name}${field.unit ? ` (${field.unit})` : ""}:** ${field.description}${field.nullable ? " Nullable." : ""}`),
    "",
    "## Supported filters",
    "",
    ...category.filters.map((filter) => `- \`${filter.name}\`: ${filter.description}`),
    "",
    "## Records",
    "",
    ...query.records.flatMap((record) => [
      `### ${record.validFrom}${record.validTo ? ` to ${record.validTo}` : " onward"}`,
      "",
      `Dimensions: ${Object.entries(record.dimensions).map(([key, value]) => `${key}=${value}`).join(", ") || "none"}`,
      "",
      "```json",
      JSON.stringify(record.data, null, 2),
      "```",
      "",
      `Source: [${record.source.publisher}](${getHttpsUrl(record.source.url)}) · verified ${record.source.verifiedOn} · license status ${record.source.licenseStatus}`,
      "",
    ]),
    "## Query more",
    "",
    `MCP endpoint: ${serverUrl}`,
    "",
    "Use `get_fact` with this category ID and one or more supported filters. Results are limited to 500 records per category; do not infer missing periods or values.",
    "",
  ].join("\n");
  await writeFile(path.join(factsDirectory, `${category.id}.md`), markdown);
}

async function writeSitemap(categories) {
  const urls = [
    homeUrl,
    `${siteUrl}/agent/`,
    `${siteUrl}/privacy/`,
    ...categories.map((category) => `${siteUrl}/facts/${encodeURIComponent(category.id)}/`),
  ];
  const sitemap = `<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">\n${urls.map((url) => `  <url><loc>${escapeXml(url)}</loc></url>`).join("\n")}\n</urlset>\n`;
  await writeFile(path.join(outputDirectory, "sitemap.xml"), sitemap);
  await writeFile(
    path.join(outputDirectory, "robots.txt"),
    `User-agent: *\nAllow: /\nSitemap: ${siteUrl}/sitemap.xml\n`,
  );
}

async function writePrivacyPage() {
  const html = `<!doctype html>
<html lang="en">
  <head>
    <meta charset="utf-8">
    <meta name="viewport" content="width=device-width, initial-scale=1">
    <title>Privacy and website usage | The Facts</title>
    <meta name="description" content="What usage information The Facts website sends to Azure Application Insights.">
    <link rel="canonical" href="${siteUrl}/privacy/">
    <link rel="stylesheet" href="${await stylesheetPath()}">
    <script type="module" src="${await pageviewScriptPath()}"></script>
  </head>
  <body>
    <main class="agent-page">
      <p class="eyebrow">Privacy</p>
      <h1>Website usage</h1>
      <p>The website sends page views and fact-query events to Azure Application Insights so the site owner can understand overall usage. Azure may also process standard browser and request metadata when it receives telemetry.</p>
      <p>Telemetry records the viewed page path. Query events contain the selected category, number of filters, and result counts. Filter names and values are not sent as telemetry.</p>
      <p>The Application Insights browser SDK is configured not to use cookies or browser storage. This site does not display a cookie banner; telemetry notice or consent requirements may still depend on your jurisdiction.</p>
      <p><a href="${basePath}">Return to The Facts</a></p>
    </main>
  </body>
</html>`;
  await mkdir(path.join(outputDirectory, "privacy"), { recursive: true });
  await writeFile(path.join(outputDirectory, "privacy", "index.html"), html);
}

async function stylesheetPath() {
  if (cssPath) {
    return cssPath;
  }

  const assetDirectory = path.join(outputDirectory, "assets");
  const files = await readdir(assetDirectory);
  const stylesheet = files.find((file) => file.endsWith(".css"));
  if (!stylesheet) {
    throw new Error("The static site build did not produce its stylesheet.");
  }

  cssPath = `${basePath}assets/${stylesheet}`;
  return cssPath;
}

async function pageviewScriptPath() {
  if (pageviewScript) {
    return pageviewScript;
  }

  const assetDirectory = path.join(outputDirectory, "assets");
  const files = await readdir(assetDirectory);
  const script = files.find((file) => file.startsWith("pageview-") && file.endsWith(".js"));
  if (!script) {
    throw new Error("The static site build did not produce its page-view telemetry script.");
  }

  pageviewScript = `${basePath}assets/${script}`;
  return pageviewScript;
}

function normalizeBasePath(value) {
  const leading = value.startsWith("/") ? value : `/${value}`;
  return leading.endsWith("/") ? leading : `${leading}/`;
}

function escapeHtml(value) {
  return String(value)
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;")
    .replaceAll('"', "&quot;")
    .replaceAll("'", "&#39;");
}

function escapeXml(value) {
  return escapeHtml(value).replaceAll("&#39;", "&apos;");
}

function getHttpsUrl(value) {
  const url = new URL(value);
  if (url.protocol !== "https:") {
    throw new Error(`Fact source URLs must use HTTPS: '${value}'.`);
  }

  return url.href;
}

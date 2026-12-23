import { detailCategory, getFacts, listCategories } from "./mcp";
import { trackFactQuery } from "./telemetry";
import type { FactCategory, FactRecord } from "./types";
import "./styles.css";

const initialCategoriesElement = document.querySelector<HTMLScriptElement>("#facts-catalog");
const initialCategories = initialCategoriesElement?.textContent
  ? JSON.parse(initialCategoriesElement.textContent) as FactCategory[]
  : [];
const categorySelect = document.querySelector<HTMLSelectElement>("#category-select")!;
const filterContainer = document.querySelector<HTMLDivElement>("#filters")!;
const categoryList = document.querySelector<HTMLDivElement>("#category-list")!;
const connectionStatus = document.querySelector<HTMLParagraphElement>("#connection-status")!;
const queryForm = document.querySelector<HTMLFormElement>("#fact-query")!;
const queryStatus = document.querySelector<HTMLParagraphElement>("#query-status")!;
const queryResults = document.querySelector<HTMLDivElement>("#query-results")!;

renderCategories(initialCategories);

void refreshCategories();

async function refreshCategories(): Promise<void> {
  try {
    const categories = await listCategories();
    renderCategories(categories);
    connectionStatus.textContent = "Connected to the live facts server.";
    connectionStatus.classList.add("is-connected");
  } catch (error) {
    connectionStatus.textContent = `Live facts are unavailable: ${getErrorMessage(error)}`;
    connectionStatus.classList.add("is-error");
  }
}

function renderCategories(categories: FactCategory[]): void {
  const selectedId = categorySelect.value;
  categorySelect.replaceChildren(new Option("Choose a category", ""));

  for (const category of categories) {
    const option = new Option(category.name, category.id);
    categorySelect.add(option);
  }

  if (categories.some((category) => category.id === selectedId)) {
    categorySelect.value = selectedId;
  }

  if (categories.length === 0) {
    categoryList.textContent = "No fact categories are currently available.";
    return;
  }

  categoryList.replaceChildren(...categories.map((category) => {
    const article = document.createElement("article");
    article.className = "category-card";

    const heading = document.createElement("h3");
    const link = document.createElement("a");
    link.href = `${import.meta.env.BASE_URL}facts/${encodeURIComponent(category.id)}/`;
    link.textContent = category.name;
    heading.append(link);

    const description = document.createElement("p");
    description.textContent = category.description;

    const meta = document.createElement("span");
    meta.className = "category-id";
    meta.textContent = category.id;

    article.append(heading, description, meta);
    return article;
  }));
}

categorySelect.addEventListener("change", () => {
  void updateFilters();
});

async function updateFilters(): Promise<void> {
  const categoryId = categorySelect.value;
  filterContainer.replaceChildren();
  queryResults.replaceChildren();
  queryStatus.textContent = "";
  if (!categoryId) {
    return;
  }

  try {
    const [category] = await detailCategory(categoryId);
    if (!category) {
      throw new Error(`The server does not recognize category '${categoryId}'.`);
    }

    for (const filter of category.filters) {
      const wrapper = document.createElement("div");
      wrapper.className = "filter-control";
      const label = document.createElement("label");
      const input = document.createElement("input");
      const inputId = `filter-${filter.name}`;
      label.htmlFor = inputId;
      label.textContent = `${filter.name} (${filter.description})`;
      input.id = inputId;
      input.name = filter.name;
      input.type = "text";
      input.placeholder = "Separate multiple values with commas";
      wrapper.append(label, input);
      filterContainer.append(wrapper);
    }
  } catch (error) {
    queryStatus.textContent = `Could not load category details: ${getErrorMessage(error)}`;
    queryStatus.classList.add("is-error");
  }
}

queryForm.addEventListener("submit", (event) => {
  event.preventDefault();
  void submitQuery();
});

async function submitQuery(): Promise<void> {
  const categoryId = categorySelect.value;
  if (!categoryId) {
    queryStatus.textContent = "Choose a category before requesting facts.";
    queryStatus.classList.add("is-error");
    return;
  }

  const filters = Object.fromEntries(
    Array.from(filterContainer.querySelectorAll<HTMLInputElement>("input"))
      .filter((input) => input.value.trim().length > 0)
      .map((input) => [
        input.name,
        input.value.split(",").map((value) => value.trim()).filter(Boolean),
      ]),
  );
  const limit = Number(new FormData(queryForm).get("limit"));

  queryStatus.textContent = "Fetching records…";
  queryStatus.classList.remove("is-error");
  queryResults.replaceChildren();
  try {
    const [result] = await getFacts(categoryId, filters, limit);
    if (!result) {
      throw new Error("The facts server returned no category result.");
    }

    renderResults(result.records, result.totalMatches, result.truncated);
    queryStatus.textContent = result.truncated
      ? `Showing ${result.records.length} of ${result.totalMatches} matching records. Refine the filters to see a smaller set.`
      : `${result.totalMatches} matching record${result.totalMatches === 1 ? "" : "s"}.`;
    trackFactQuery(categoryId, Object.keys(filters).length, result.records.length, result.totalMatches);
  } catch (error) {
    queryStatus.textContent = `Could not fetch facts: ${getErrorMessage(error)}`;
    queryStatus.classList.add("is-error");
  }
}

function renderResults(records: FactRecord[], totalMatches: number, truncated: boolean): void {
  const heading = document.createElement("h3");
  heading.textContent = `${totalMatches} matching record${totalMatches === 1 ? "" : "s"}`;
  const list = document.createElement("div");
  list.className = "record-list";

  for (const record of records) {
    const article = document.createElement("article");
    article.className = "record";
    const title = document.createElement("h4");
    title.textContent = `${record.validFrom}${record.validTo ? ` to ${record.validTo}` : " onward"}`;

    const dimensions = document.createElement("p");
    dimensions.className = "record-dimensions";
    dimensions.textContent = Object.entries(record.dimensions)
      .map(([key, value]) => `${key}: ${value}`)
      .join(" · ");

    const data = document.createElement("pre");
    data.textContent = JSON.stringify(record.data, null, 2);

    const source = document.createElement("p");
    source.className = "record-source";
    source.append(document.createTextNode(
      `${record.source.publisher} · verified ${record.source.verifiedOn} · license ${record.source.licenseStatus} · `,
    ));
    const sourceLink = document.createElement("a");
    sourceLink.href = getHttpsUrl(record.source.url);
    sourceLink.target = "_blank";
    sourceLink.rel = "noopener noreferrer";
    sourceLink.textContent = "Source";
    source.append(sourceLink);
    article.append(title, dimensions, data, source);
    list.append(article);
  }

  if (truncated) {
    const note = document.createElement("p");
    note.className = "truncation-note";
    note.textContent = "More results are available; add a filter or increase the limit.";
    list.append(note);
  }

  queryResults.replaceChildren(heading, list);
}

function getErrorMessage(error: unknown): string {
  return error instanceof Error ? error.message : "Unexpected error.";
}

function getHttpsUrl(value: string): string {
  const url = new URL(value);
  if (url.protocol !== "https:") {
    throw new Error("A fact record contained a non-HTTPS source URL.");
  }

  return url.href;
}

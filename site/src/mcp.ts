import { Client, StreamableHTTPClientTransport } from "@modelcontextprotocol/client";
import type {
  FactCategory,
  FactQueryResult,
} from "./types";

const endpoint = import.meta.env.VITE_MCP_ENDPOINT;
let client: Client | undefined;
let connecting: Promise<Client> | undefined;

async function getClient(): Promise<Client> {
  if (client) {
    return client;
  }

  if (!endpoint) {
    throw new Error("The MCP server endpoint is not configured for this website.");
  }

  connecting ??= (async () => {
    const connectedClient = new Client({ name: "the-facts-website", version: "1.0.0" });
    await connectedClient.connect(new StreamableHTTPClientTransport(new URL(endpoint)));
    client = connectedClient;
    return connectedClient;
  })();

  try {
    return await connecting;
  } finally {
    connecting = undefined;
  }
}

async function callTool<T>(name: string, args: Record<string, unknown>): Promise<T> {
  const result = await (await getClient()).callTool({ name, arguments: args });
  if (result.isError) {
    throw new Error(`The facts server reported an error while running ${name}.`);
  }

  const text = result.content
    .filter((item) => item.type === "text")
    .map((item) => item.text)
    .join("\n");
  if (!text) {
    throw new Error(`The facts server returned no data for ${name}.`);
  }

  return JSON.parse(text) as T;
}

export const listCategories = () =>
  callTool<FactCategory[]>("list_categories", {});

export const detailCategory = (categoryId: string) =>
  callTool<FactCategory[]>("detail_category", { categoryIds: [categoryId] });

export const getFacts = (
  categoryId: string,
  filters: Record<string, string[]>,
  limit: number,
) => callTool<FactQueryResult[]>("get_fact", {
  categoryIds: [categoryId],
  filters,
  limit,
});

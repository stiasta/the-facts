export interface FactCategory {
  id: string;
  country: string;
  name: string;
  description: string;
  dataPath: string;
  fields: FactField[];
  filters: FactFilter[];
}

export interface FactField {
  name: string;
  type: string;
  unit: string | null;
  description: string;
  nullable: boolean;
}

export interface FactFilter {
  name: string;
  type: string;
  description: string;
}

export interface FactRecord {
  id: string;
  dimensions: Record<string, string>;
  validFrom: string;
  validTo: string | null;
  data: Record<string, unknown>;
  source: FactSource;
}

export interface FactSource {
  publisher: string;
  url: string;
  lastUpdated: string | null;
  verifiedOn: string;
  licenseStatus: string;
}

export interface FactQueryResult {
  categoryId: string;
  totalMatches: number;
  limit: number;
  truncated: boolean;
  records: FactRecord[];
}

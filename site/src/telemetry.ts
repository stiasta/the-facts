import { ApplicationInsights } from "@microsoft/applicationinsights-web";

const connectionString = import.meta.env.VITE_APPINSIGHTS_CONNECTION_STRING;
const appInsights = connectionString
  ? new ApplicationInsights({
    config: {
      connectionString,
      disableCookiesUsage: true,
      isStorageUseDisabled: true,
      enableAutoRouteTracking: false,
      disableAjaxTracking: true,
      disableFetchTracking: true,
      disableExceptionTracking: true,
    },
  })
  : undefined;

appInsights?.loadAppInsights();

export function trackFactQuery(
  categoryId: string,
  filterCount: number,
  resultCount: number,
  totalMatches: number,
): void {
  appInsights?.trackEvent({
    name: "fact_query",
    properties: {
      category_id: categoryId,
      filter_count: String(filterCount),
    },
    measurements: {
      result_count: resultCount,
      total_matches: totalMatches,
    },
  });
}

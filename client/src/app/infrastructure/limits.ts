/**
 * UI budgets shared by views: paging and field lengths mirror the server's
 * `IngestionLimits`/`EventLimits` and `EventQueries` page sizes so the client never
 * asks for more than the server accepts. The server validates every value regardless.
 */
export const limits = {
  pageSize: 25,
  maxPageSize: 100,
  titleLength: 200,
  typeLength: 64,
  commentLength: 2000,
} as const;

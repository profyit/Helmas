/** Role names as they appear in access-token claims; the server owns their meaning. */
export const ROLES = {
  dispatcher: 'Dispatcher',
  technician: 'Technician',
} as const;

export type Role = (typeof ROLES)[keyof typeof ROLES];

/** Only these local destinations may survive the validated OIDC round trip. */
export function notificationPath(value: string): string | undefined {
  return value === '/notifications' ||
    /^\/events\/[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(value)
    ? value
    : undefined;
}

export function notificationReturnPath(state: string): string | undefined {
  try {
    // angular-oauth2-oidc exposes additional state still URL-encoded.
    return notificationPath(decodeURIComponent(state));
  } catch {
    return undefined;
  }
}

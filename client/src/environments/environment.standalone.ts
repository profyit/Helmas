export const environment = {
  timing: {
    logoutTimeoutMs: 5000,
    liveReconnectDelayMs: 2000,
    pushRegistrationTimeoutMs: 5000,
  },
  production: true,
  apiBaseUrl: 'https://localhost:5501',
  oidcAuthority: 'https://localhost:5501/',
  oidcClientId: 'field-events-client',
  hubUrl: 'https://localhost:5501/hubs/events',
};

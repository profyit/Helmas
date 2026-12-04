export const environment = {
  timing: {
    logoutTimeoutMs: 5000,
    liveReconnectDelayMs: 2000,
    pushRegistrationTimeoutMs: 5000,
  },
  production: false,
  apiBaseUrl: 'https://localhost:5001',
  oidcAuthority: 'https://localhost:5001/',
  oidcClientId: 'field-events-client',
  hubUrl: 'https://localhost:5001/hubs/events',
};

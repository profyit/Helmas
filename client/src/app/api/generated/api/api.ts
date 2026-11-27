export * from './accountEndpoints.service';
export * from './events.service';
export * from './fieldEventManagementBackend.service';
export * from './identityEndpoints.service';
export * from './ingestion.service';
export * from './notifications.service';
import { AccountEndpointsService } from './accountEndpoints.service';
import { EventsService } from './events.service';
import { FieldEventManagementBackendService } from './fieldEventManagementBackend.service';
import { IdentityEndpointsService } from './identityEndpoints.service';
import { IngestionService } from './ingestion.service';
import { NotificationsService } from './notifications.service';
export const APIS = [
  AccountEndpointsService,
  EventsService,
  FieldEventManagementBackendService,
  IdentityEndpointsService,
  IngestionService,
  NotificationsService,
];

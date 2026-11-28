export * from './accountEndpoints.service';
export * from './assignments.service';
export * from './events.service';
export * from './fieldEventManagementBackend.service';
export * from './identityEndpoints.service';
export * from './ingestion.service';
export * from './notifications.service';
export * from './push.service';
export * from './workflow.service';
import { AccountEndpointsService } from './accountEndpoints.service';
import { AssignmentsService } from './assignments.service';
import { EventsService } from './events.service';
import { FieldEventManagementBackendService } from './fieldEventManagementBackend.service';
import { IdentityEndpointsService } from './identityEndpoints.service';
import { IngestionService } from './ingestion.service';
import { NotificationsService } from './notifications.service';
import { PushService } from './push.service';
import { WorkflowService } from './workflow.service';
export const APIS = [
  AccountEndpointsService,
  AssignmentsService,
  EventsService,
  FieldEventManagementBackendService,
  IdentityEndpointsService,
  IngestionService,
  NotificationsService,
  PushService,
  WorkflowService,
];

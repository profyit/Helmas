import { AssignmentRequestStatus } from '@app/api/generated/model/assignmentRequestStatus';
import { AuditActorType } from '@app/api/generated/model/auditActorType';
import { EventAction } from '@app/api/generated/model/eventAction';
import { EventPriority } from '@app/api/generated/model/eventPriority';
import { EventStatus } from '@app/api/generated/model/eventStatus';
import { EventTrigger } from '@app/api/generated/model/eventTrigger';
import { NotificationKind } from '@app/api/generated/model/notificationKind';

const STATUS: Record<EventStatus, string> = {
  [EventStatus.New]: 'New',
  [EventStatus.Assigned]: 'Assigned',
  [EventStatus.InProgress]: 'InProgress',
  [EventStatus.Waiting]: 'Waiting',
  [EventStatus.Closed]: 'Closed',
  [EventStatus.Cancelled]: 'Cancelled',
};

const PRIORITY: Record<EventPriority, string> = {
  [EventPriority.Low]: 'Low',
  [EventPriority.Normal]: 'Normal',
  [EventPriority.High]: 'High',
  [EventPriority.Critical]: 'Critical',
};

const ACTION: Record<EventAction, string> = {
  [EventAction.Created]: 'Created',
  [EventAction.Assign]: 'Assign',
  [EventAction.Reassign]: 'Reassign',
  [EventAction.Start]: 'Start',
  [EventAction.Wait]: 'Wait',
  [EventAction.Resume]: 'Resume',
  [EventAction.Close]: 'Close',
  [EventAction.Cancel]: 'Cancel',
  [EventAction.ChangePriority]: 'ChangePriority',
  [EventAction.AddComment]: 'AddComment',
  [EventAction.RequestCreated]: 'RequestCreated',
  [EventAction.RequestApproved]: 'RequestApproved',
  [EventAction.RequestRejected]: 'RequestRejected',
  [EventAction.RequestWithdrawn]: 'RequestWithdrawn',
};

const REQUEST_STATUS: Record<AssignmentRequestStatus, string> = {
  [AssignmentRequestStatus.Pending]: 'Pending',
  [AssignmentRequestStatus.Approved]: 'Approved',
  [AssignmentRequestStatus.Rejected]: 'Rejected',
  [AssignmentRequestStatus.Withdrawn]: 'Withdrawn',
};

const ACTOR_TYPE: Record<AuditActorType, string> = {
  [AuditActorType.Machine]: 'Machine',
  [AuditActorType.Human]: 'Human',
};

const NOTIFICATION_KIND: Record<NotificationKind, string> = {
  [NotificationKind.EventCreated]: 'Event created',
  [NotificationKind.AssignmentChanged]: 'Assignment changed',
  [NotificationKind.StatusChanged]: 'Status changed',
  [NotificationKind.AssignmentRequested]: 'Assignment requested',
  [NotificationKind.CommentAdded]: 'Comment added',
  [NotificationKind.RequestDecided]: 'Request decided',
  [NotificationKind.PriorityChanged]: 'Priority changed',
  [NotificationKind.EventRemoved]: 'Event removed',
};

const TRIGGER: Record<EventTrigger, string> = {
  [EventTrigger.Assign]: 'Assign',
  [EventTrigger.Start]: 'Start',
  [EventTrigger.Wait]: 'Wait',
  [EventTrigger.Resume]: 'Resume',
  [EventTrigger.Close]: 'Close',
  [EventTrigger.Cancel]: 'Cancel',
};

/**
 * Display text for contract enums. Enum values travel over the API as numbers and are
 * only ever turned into words here, so user-facing wording changes in this one file.
 */
export const labels = {
  status: (value: EventStatus): string => STATUS[value],
  priority: (value: EventPriority): string => PRIORITY[value],
  action: (value: EventAction): string => ACTION[value],
  trigger: (value: EventTrigger): string => TRIGGER[value],
  requestStatus: (value: AssignmentRequestStatus): string => REQUEST_STATUS[value],
  actorType: (value: AuditActorType): string => ACTOR_TYPE[value],
  notificationKind: (value: NotificationKind): string => NOTIFICATION_KIND[value],
  presence: (online: boolean): string => (online ? 'Online' : 'Offline'),
};

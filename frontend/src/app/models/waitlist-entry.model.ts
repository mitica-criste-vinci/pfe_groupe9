export enum WaitlistEntryStatus {
  Registered = 'Registered',
  Accepted = 'Accepted',
  Canceled = 'Canceled',
  Failed = 'Failed'
}

export interface WaitlistEntry {
  id: number;
  sessionId: number;
  activityName: string;
  startsAtUtc: string;
  partySize: number;
  paymentMethod: 'Cash' | 'Subscription';
  status: WaitlistEntryStatus;
  canRestore: boolean;
}

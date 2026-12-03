export interface NotificationItem {
  id: number;
  title: string;
  message: string;
  createdAtUtc: string;
  readAtUtc: string | null;
}

export interface UnreadNotificationCount {
  unreadCount: number;
}

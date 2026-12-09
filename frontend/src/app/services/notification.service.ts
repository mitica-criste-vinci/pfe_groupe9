import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { EMPTY, Subscription, catchError, forkJoin, switchMap, tap, timer } from 'rxjs';
import { API_URL } from '../config/api-url';
import { NotificationItem, UnreadNotificationCount } from '../models/notification.model';

@Injectable({ providedIn: 'root' })
export class NotificationService {
  private readonly http = inject(HttpClient);
  private polling?: Subscription;

  readonly notifications = signal<NotificationItem[]>([]);
  readonly unreadCount = signal(0);
  readonly unavailable = signal(false);

  startPolling(): void {
    this.stopPolling();
    this.polling = timer(0, 60_000).pipe(
      switchMap(() => forkJoin({
        notifications: this.http.get<NotificationItem[]>(`${API_URL}/notifications`),
        count: this.http.get<UnreadNotificationCount>(`${API_URL}/notifications/unread-count`)
      }).pipe(
        tap(({ notifications, count }) => {
          this.notifications.set(notifications);
          this.unreadCount.set(count.unreadCount);
          this.unavailable.set(false);
        }),
        catchError(() => {
          this.unavailable.set(true);
          return EMPTY;
        })
      ))
    ).subscribe();
  }

  stopPolling(): void {
    this.polling?.unsubscribe();
    this.polling = undefined;
    this.notifications.set([]);
    this.unreadCount.set(0);
    this.unavailable.set(false);
  }

  markAsRead(notification: NotificationItem): void {
    if (notification.readAtUtc !== null) return;

    this.http.patch<void>(`${API_URL}/notifications/${notification.id}/read`, {}).subscribe({
      next: () => {
        const readAtUtc = new Date().toISOString();
        this.notifications.update((items) => items.map((item) =>
          item.id === notification.id ? { ...item, readAtUtc } : item
        ));
        this.unreadCount.update((count) => Math.max(0, count - 1));
        this.unavailable.set(false);
      },
      error: () => this.unavailable.set(true)
    });
  }
}

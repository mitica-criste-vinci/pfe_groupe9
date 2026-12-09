import { Component, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { PendingExtensionRequest } from '../../../models/billing.models';
import { AdminService } from '../../../services/admin.service';
import { apiError, formatDate, formatDateTime } from '../../../utils/billing-format';
import {
  ApproveExtensionRequestDialogComponent, ApproveExtensionRequestDialogData
} from '../approve-extension-request-dialog/approve-extension-request-dialog.component';
import {
  RejectExtensionRequestDialogComponent, RejectExtensionRequestDialogData
} from '../reject-extension-request-dialog/reject-extension-request-dialog.component';

@Component({
  selector: 'app-extension-requests',
  standalone: true,
  imports: [RouterLink, MatButtonModule],
  templateUrl: './extension-requests.component.html',
  styleUrl: './extension-requests.component.css'
})
export class ExtensionRequestsComponent {
  private readonly admin = inject(AdminService);
  private readonly dialog = inject(MatDialog);
  private readonly snack = inject(MatSnackBar);

  readonly requests = signal<PendingExtensionRequest[]>([]);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly busyRequestId = signal<number | null>(null);

  readonly formatDate = formatDate;
  readonly formatDateTime = formatDateTime;

  constructor() {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set('');
    this.admin.getPendingExtensionRequests().subscribe({
      next: requests => {
        this.requests.set(requests);
        this.loading.set(false);
      },
      error: error => {
        this.error.set(apiError(error, 'Impossible de charger les demandes.'));
        this.loading.set(false);
      }
    });
  }

  categoryLabel(category: PendingExtensionRequest['category']): string {
    return category === 'MedicalCertificate' ? 'Certificat médical' : 'Autre motif';
  }

  downloadCertificate(request: PendingExtensionRequest): void {
    if (!request.certificateFileName || this.busyRequestId() !== null) return;
    this.busyRequestId.set(request.id);
    this.admin.getExtensionCertificate(request.id).subscribe({
      next: certificate => {
        const url = URL.createObjectURL(certificate);
        const link = document.createElement('a');
        link.href = url;
        link.download = request.certificateFileName ?? `certificat-${request.id}.pdf`;
        link.click();
        URL.revokeObjectURL(url);
        this.busyRequestId.set(null);
      },
      error: error => {
        this.busyRequestId.set(null);
        this.snack.open(apiError(error, 'Impossible de télécharger le certificat.'), 'OK', { duration: 6000 });
      }
    });
  }

  approve(request: PendingExtensionRequest): void {
    if (this.busyRequestId() !== null) return;
    this.busyRequestId.set(request.id);
    this.dialog.open<
      ApproveExtensionRequestDialogComponent, ApproveExtensionRequestDialogData, boolean
    >(ApproveExtensionRequestDialogComponent, {
      width: '480px',
      data: {
        clientName: request.clientName,
        activityName: request.activityName,
        startsOn: formatDate(request.startsOn),
        endsOn: formatDate(request.endsOn),
        daysRequested: request.daysRequested,
        currentExpiresAt: formatDate(request.currentExpiresAtUtc)
      }
    }).afterClosed().subscribe(confirmed => {
      if (!confirmed) {
        this.busyRequestId.set(null);
        return;
      }
      this.admin.approveExtensionRequest(request.id).subscribe({
        next: () => this.complete(request, 'Demande acceptée et abonnement prolongé.'),
        error: (error: HttpErrorResponse) => this.fail(error)
      });
    });
  }

  reject(request: PendingExtensionRequest): void {
    if (this.busyRequestId() !== null) return;
    this.dialog.open<
      RejectExtensionRequestDialogComponent, RejectExtensionRequestDialogData, string
    >(RejectExtensionRequestDialogComponent, {
      width: '480px',
      data: {
        clientName: request.clientName,
        activityName: request.activityName,
        startsOn: formatDate(request.startsOn),
        endsOn: formatDate(request.endsOn)
      }
    }).afterClosed().subscribe(reason => {
      if (!reason) return;
      this.busyRequestId.set(request.id);
      this.admin.rejectExtensionRequest(request.id, reason).subscribe({
        next: () => this.complete(request, 'Demande refusée.'),
        error: (error: HttpErrorResponse) => this.fail(error)
      });
    });
  }

  private complete(request: PendingExtensionRequest, message: string): void {
    this.busyRequestId.set(null);
    this.snack.open(message, 'OK', { duration: 5000 });
    this.requests.update(items => items.filter(item => item.id !== request.id));
  }

  private fail(error: HttpErrorResponse): void {
    this.busyRequestId.set(null);
    this.snack.open(apiError(error), 'OK', { duration: 7000 });
    if (error.status === 409) this.load();
  }
}

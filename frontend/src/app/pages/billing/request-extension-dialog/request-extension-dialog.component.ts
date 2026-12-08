import { Component, computed, inject, signal } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';

export interface RequestExtensionDialogData {
  activityName: string;
  planName: string;
  expiresAtUtc: string;
}

export interface RequestExtensionDialogResult {
  category: 'MedicalCertificate' | 'Other';
  startsOn: string;
  endsOn: string;
  comment: string;
  certificate: File | null;
}

const dateFormatter = new Intl.DateTimeFormat('fr-BE', {
  timeZone: 'Europe/Brussels',
  dateStyle: 'long'
});

@Component({
  selector: 'app-request-extension-dialog',
  standalone: true,
  imports: [MatDialogModule, MatButtonModule],
  templateUrl: './request-extension-dialog.component.html',
  styleUrl: './request-extension-dialog.component.css'
})
export class RequestExtensionDialogComponent {
  readonly data = inject<RequestExtensionDialogData>(MAT_DIALOG_DATA);
  private readonly dialogRef =
    inject<MatDialogRef<RequestExtensionDialogComponent, RequestExtensionDialogResult>>(MatDialogRef);

  readonly category = signal<'MedicalCertificate' | 'Other'>('MedicalCertificate');
  readonly startsOn = signal('');
  readonly endsOn = signal('');
  readonly comment = signal('');
  readonly certificate = signal<File | null>(null);
  readonly fileError = signal('');
  readonly currentExpiry = dateFormatter.format(new Date(this.data.expiresAtUtc));
  readonly dayCount = computed(() => {
    const start = this.startsOn();
    const end = this.endsOn();
    if (!start || !end || start > end) return 0;
    return Math.round((Date.parse(`${end}T00:00:00Z`) - Date.parse(`${start}T00:00:00Z`)) / 86_400_000) + 1;
  });
  readonly valid = computed(() =>
    this.dayCount() >= 1
    && this.dayCount() <= 365
    && (this.category() !== 'MedicalCertificate' || this.certificate() !== null)
    && (this.category() !== 'Other' || !!this.comment().trim())
    && !this.fileError());

  setCategory(value: string): void {
    if (value === 'MedicalCertificate' || value === 'Other') {
      this.category.set(value);
      this.fileError.set('');
      if (value === 'Other') this.certificate.set(null);
    }
  }

  onCategory(event: Event): void {
    this.setCategory((event.target as HTMLSelectElement).value);
  }

  setDate(field: 'startsOn' | 'endsOn', event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    if (field === 'startsOn') this.startsOn.set(value);
    else this.endsOn.set(value);
  }

  setComment(event: Event): void {
    this.comment.set((event.target as HTMLTextAreaElement).value);
  }

  selectCertificate(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0] ?? null;
    this.fileError.set('');
    if (!file) {
      this.certificate.set(null);
      return;
    }
    if (!file.name.toLowerCase().endsWith('.pdf') || file.size > 5 * 1024 * 1024 || file.size === 0) {
      this.certificate.set(null);
      this.fileError.set('Choisissez un fichier PDF valide de 5 Mo maximum.');
      input.value = '';
      return;
    }
    this.certificate.set(file);
  }

  submit(): void {
    if (!this.valid()) return;
    this.dialogRef.close({
      category: this.category(),
      startsOn: this.startsOn(),
      endsOn: this.endsOn(),
      comment: this.comment().trim(),
      certificate: this.certificate()
    });
  }
}

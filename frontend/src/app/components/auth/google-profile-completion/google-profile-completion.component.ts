import { Component, EventEmitter, Input, OnChanges, Output, SimpleChanges, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, ValidatorFn, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { GoogleProfileCompletion, GoogleProfileCompletionRequest } from '../../../models/auth.models';

const notFutureDate: ValidatorFn = (control) => {
  if (!control.value) return null;
  const selectedDate = new Date(`${control.value}T00:00:00`);
  const today = new Date();
  today.setHours(0, 0, 0, 0);
  return selectedDate > today ? { futureDate: true } : null;
};

@Component({
  selector: 'app-google-profile-completion',
  standalone: true,
  imports: [ReactiveFormsModule, MatButtonModule, MatFormFieldModule, MatInputModule],
  templateUrl: './google-profile-completion.component.html',
  styleUrl: './google-profile-completion.component.css'
})
export class GoogleProfileCompletionComponent implements OnChanges {
  private readonly formBuilder = inject(FormBuilder).nonNullable;

  @Input({ required: true }) profile!: GoogleProfileCompletion;
  @Input() loading = false;
  @Input() errorMessage = '';
  @Output() readonly completed = new EventEmitter<GoogleProfileCompletionRequest>();
  @Output() readonly cancelled = new EventEmitter<void>();

  readonly form = this.formBuilder.group({
    firstName: ['', [Validators.required, Validators.maxLength(100)]],
    lastName: ['', [Validators.required, Validators.maxLength(100)]],
    birthDate: ['', [Validators.required, notFutureDate]],
    address: ['', [Validators.required, Validators.minLength(5), Validators.maxLength(300)]]
  });

  ngOnChanges(changes: SimpleChanges): void {
    if (!changes['profile'] || !this.profile) return;
    this.form.setValue({
      firstName: this.profile.firstName ?? '',
      lastName: this.profile.lastName ?? '',
      birthDate: '',
      address: ''
    });
  }

  submit(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.loading) return;
    this.completed.emit(this.form.getRawValue());
  }
}

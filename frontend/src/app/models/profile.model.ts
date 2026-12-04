export interface MemberProfile {
  firstName: string;
  lastName: string;
  birthDate: string;
  address: string;
  email: string;
  phoneNumber: string | null;
  smsContactConsent: boolean;
}

export type UpdateProfileRequest = MemberProfile;

export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
  confirmNewPassword: string;
}

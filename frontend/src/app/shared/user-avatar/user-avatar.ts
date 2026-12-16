import {
  Component,
  Input
} from '@angular/core';

import { API_URL } from '../../core/api';

@Component({
  selector: 'app-user-avatar',
  standalone: true,
  templateUrl: './user-avatar.html',
  styleUrl: './user-avatar.css'
})
export class UserAvatar {

  @Input() userId: string | null | undefined = null;

  @Input() avatarFilename: string | null | undefined = null;

  @Input() size = 28;

  imageError = false;

  get avatarUrl(): string {

    if (!this.userId || !this.avatarFilename) {
      return '';
    }

    return `${API_URL}/api/profile/avatar/${this.userId}`;
  }

  get hasAvatar(): boolean {

    return !!this.avatarUrl && !this.imageError;
  }

  onImageError(): void {
    this.imageError = true;
  }

  ngOnChanges(): void {
    this.imageError = false;
  }
}
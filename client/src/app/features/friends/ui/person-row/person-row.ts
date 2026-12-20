import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { UserSummary, initialsOf } from '../../../../domain/models/friend.model';

/**
 * One learner in a list: initials avatar, name and @username. Buttons are projected in,
 * so the same row serves search results, requests and friends.
 */
@Component({
  selector: 'lh-person-row',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="row">
      <span class="avatar" aria-hidden="true">{{ initials() }}</span>

      <span class="text">
        <span class="name">{{ user().displayName }}</span>
        @if (subtitle()) {
          <span class="sub">{{ subtitle() }}</span>
        }
      </span>

      <span class="actions">
        <ng-content />
      </span>
    </div>
  `,
  styleUrl: './person-row.scss',
})
export class PersonRow {
  readonly user = input.required<UserSummary>();

  /** Replaces the @username line, e.g. "wants to be friends". */
  readonly note = input<string | undefined>(undefined);

  protected readonly initials = computed(() => initialsOf(this.user()));

  protected readonly subtitle = computed(() => {
    const username = this.user().username;
    const note = this.note();
    if (username && note) {
      return `@${username} · ${note}`;
    }
    return note ?? (username ? `@${username}` : '');
  });
}

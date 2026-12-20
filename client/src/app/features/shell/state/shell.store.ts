import { Injectable, signal } from '@angular/core';

/**
 * What the shell chrome should show for the screen currently on top: its title, whether
 * the header's back affordance applies, and where it leads. Pages set this when they load.
 */
@Injectable({ providedIn: 'root' })
export class ShellStore {
  private readonly titleState = signal('LingoHop');
  private readonly backState = signal(false);
  private readonly backToState = signal('/');

  readonly title = this.titleState.asReadonly();
  readonly canGoBack = this.backState.asReadonly();
  readonly backTo = this.backToState.asReadonly();

  /**
   * @param canGoBack whether this screen is a detail view the learner can back out of.
   * @param backTo where back leads; Home unless the screen sits under another tab.
   */
  setChrome(title: string, canGoBack: boolean, backTo = '/'): void {
    this.titleState.set(title);
    this.backState.set(canGoBack);
    this.backToState.set(backTo);
  }
}

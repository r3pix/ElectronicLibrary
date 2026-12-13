import { BreakpointObserver } from '@angular/cdk/layout';
import { Injectable, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { map } from 'rxjs';

const HANDSET = '(max-width: 599.98px)';
const TABLET = '(min-width: 600px) and (max-width: 1023.98px)';

export type LayoutSize = 'handset' | 'tablet' | 'desktop';

// One place for the breakpoints the templates switch on: phones below 600px, tablets up to 1024px, desktops above.
// Pure styling differences stay in the SCSS media queries; this is for what the templates render differently
// (table columns, toolbar contents).
@Injectable({ providedIn: 'root' })
export class LayoutService {
  private readonly breakpoints = inject(BreakpointObserver);

  readonly size = toSignal(
    this.breakpoints
      .observe([HANDSET, TABLET])
      .pipe(map((state): LayoutSize => (state.breakpoints[HANDSET] ? 'handset' : state.breakpoints[TABLET] ? 'tablet' : 'desktop'))),
    { initialValue: this.currentSize() }
  );

  readonly isHandset = computed(() => this.size() === 'handset');

  private currentSize(): LayoutSize {
    if (this.breakpoints.isMatched(HANDSET)) return 'handset';
    if (this.breakpoints.isMatched(TABLET)) return 'tablet';
    return 'desktop';
  }
}

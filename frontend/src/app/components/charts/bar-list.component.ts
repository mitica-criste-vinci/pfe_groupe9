import { Component, computed, input } from '@angular/core';
import { CHART_COLORS } from './chart.models';

export interface BarListItem {
  label: string;
  /** Valeur qui fixe la longueur de la barre. */
  value: number;
  /** Texte affiché à droite (ex. « 72 % · 340 places »). */
  display: string;
  /** Complément affiché sous le libellé. */
  hint?: string;
}

/**
 * Barres horizontales triées, valeur écrite en clair à côté de chaque barre :
 * pour comparer des activités, des moyens de paiement, des clients…
 */
@Component({
  selector: 'app-bar-list',
  standalone: true,
  template: `
    <ul class="bar-list" [attr.aria-label]="caption()">
      @for (item of items(); track item.label) {
        <li [title]="item.label + ' : ' + item.display">
          <span class="bar-label">{{ item.label }}@if (item.hint) { <small>{{ item.hint }}</small> }</span>
          <span class="bar-track"><span class="bar-fill" [style.width.%]="width(item.value)" [style.background]="color()"></span></span>
          <span class="bar-value">{{ item.display }}</span>
        </li>
      } @empty {
        <li class="empty">{{ empty() }}</li>
      }
    </ul>
  `,
  styleUrl: './charts.css'
})
export class BarListComponent {
  readonly items = input.required<BarListItem[]>();
  readonly caption = input('');
  readonly empty = input('Aucune donnée.');
  readonly color = input<string>(CHART_COLORS.blue);
  /** Échelle fixe (ex. 100 pour des pourcentages) ; sinon la plus grande valeur. */
  readonly scale = input<number | null>(null);

  private readonly max = computed(() => this.scale() ?? Math.max(1, ...this.items().map(item => item.value)));

  width(value: number): number {
    return Math.max(0, Math.min(100, value / this.max() * 100));
  }
}

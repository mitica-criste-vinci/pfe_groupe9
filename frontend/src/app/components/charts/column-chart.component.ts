import { Component, computed, input, signal } from '@angular/core';
import { ChartPoint, ChartSeries, formatNumber, niceMax } from './chart.models';

/**
 * Histogramme vertical, simple ou empilé. Survol : infobulle par colonne.
 * Un tableau des données (repliable) accompagne toujours le graphique.
 */
@Component({
  selector: 'app-column-chart',
  standalone: true,
  template: `
    <figure class="chart" [attr.aria-label]="caption()">
      @if (series().length > 1) {
        <ul class="legend">
          @for (s of series(); track s.key) {
            <li><span class="swatch" [style.background]="s.color"></span>{{ s.label }}</li>
          }
        </ul>
      }
      <div class="plot" [style.height.px]="height()" (mouseleave)="hover.set(null)">
        <div class="grid" aria-hidden="true">
          @for (tick of ticks(); track tick) {
            <div class="tick" [style.bottom.%]="tick / max() * 100"><span>{{ format()(tick) }}</span></div>
          }
        </div>
        <div class="columns">
          @for (point of points(); track $index; let i = $index) {
            <div class="slot" [class.dim]="hover() !== null && hover() !== i" (mouseenter)="hover.set(i)"
                 (focus)="hover.set(i)" (blur)="hover.set(null)" tabindex="0" [attr.aria-label]="describe(point)">
              <div class="stack" [style.height.%]="total(point) / max() * 100">
                @for (s of series(); track s.key) {
                  @if ((point.values[s.key] ?? 0) > 0) {
                    <span class="segment" [style.background]="s.color" [style.flex-grow]="point.values[s.key]"></span>
                  }
                }
              </div>
              @if (hover() === i) {
                <div class="tooltip" [class.left]="i > points().length / 2" role="status">
                  <strong>{{ point.title ?? point.label }}</strong>
                  @for (s of series(); track s.key) {
                    <span><i class="swatch" [style.background]="s.color"></i>{{ s.label }} : {{ format()(point.values[s.key] ?? 0) }}</span>
                  }
                  @if (series().length > 1 && stacked()) { <span class="total">Total : {{ format()(total(point)) }}</span> }
                </div>
              }
            </div>
          }
        </div>
      </div>
      <div class="axis" aria-hidden="true">
        @for (point of points(); track $index; let i = $index) {
          <span>{{ i % labelEvery() === 0 ? point.label : '' }}</span>
        }
      </div>
      <details class="data">
        <summary>Voir les données</summary>
        <table>
          <thead><tr><th scope="col">{{ caption() }}</th>@for (s of series(); track s.key) { <th scope="col">{{ s.label }}</th> }</tr></thead>
          <tbody>
            @for (point of points(); track $index) {
              <tr><th scope="row">{{ point.title ?? point.label }}</th>@for (s of series(); track s.key) { <td>{{ format()(point.values[s.key] ?? 0) }}</td> }</tr>
            }
          </tbody>
        </table>
      </details>
    </figure>
  `,
  styleUrl: './charts.css'
})
export class ColumnChartComponent {
  readonly series = input.required<ChartSeries[]>();
  readonly points = input.required<ChartPoint[]>();
  readonly caption = input('Période');
  readonly height = input(200);
  /** Empilé : les séries s'additionnent (sinon une seule série est attendue). */
  readonly stacked = input(true);
  readonly format = input<(value: number) => string>(formatNumber);

  readonly hover = signal<number | null>(null);
  readonly max = computed(() => niceMax(Math.max(0, ...this.points().map(point => this.total(point)))));
  readonly ticks = computed(() => [0, this.max() / 2, this.max()]);
  /** Au-delà de ~14 colonnes, un libellé sur deux (ou plus) pour éviter les chevauchements. */
  readonly labelEvery = computed(() => Math.max(1, Math.ceil(this.points().length / 14)));

  total(point: ChartPoint): number {
    return this.series().reduce((sum, s) => sum + (point.values[s.key] ?? 0), 0);
  }

  describe(point: ChartPoint): string {
    return `${point.title ?? point.label} : ` + this.series().map(s => `${s.label} ${this.format()(point.values[s.key] ?? 0)}`).join(', ');
  }
}

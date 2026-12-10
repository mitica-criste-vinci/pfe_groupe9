import { Component, computed, input, signal } from '@angular/core';
import { ChartPoint, ChartSeries, formatNumber, niceMax } from './chart.models';

/**
 * Courbes sur un seul axe. Survol : ligne verticale + infobulle avec toutes les séries du point.
 * Les tracés SVG s'étirent à la largeur disponible ; points et textes restent en HTML (non déformés).
 */
@Component({
  selector: 'app-line-chart',
  standalone: true,
  template: `
    <figure class="chart" [attr.aria-label]="caption()">
      <ul class="legend">
        @for (s of series(); track s.key) {
          <li><span class="swatch" [class.dashed]="s.reference" [style.background]="s.reference ? 'none' : s.color" [style.border-color]="s.color"></span>{{ s.label }}</li>
        }
      </ul>
      <div class="plot" [style.height.px]="height()" (mouseleave)="hover.set(null)">
        <div class="grid" aria-hidden="true">
          @for (tick of ticks(); track tick) {
            <div class="tick" [style.bottom.%]="tick / max() * 100"><span>{{ format()(tick) }}</span></div>
          }
        </div>
        <div class="lines">
          <svg viewBox="0 0 1000 100" preserveAspectRatio="none" aria-hidden="true">
            @for (s of series(); track s.key) {
              <polyline [attr.points]="path(s)" fill="none" [attr.stroke]="s.color" vector-effect="non-scaling-stroke"
                        [attr.stroke-width]="2" [attr.stroke-dasharray]="s.reference ? '5 4' : null"
                        stroke-linejoin="round" stroke-linecap="round" />
            }
          </svg>
          @if (hover() !== null) {
            <div class="crosshair" [style.left.%]="x(hover()!)"></div>
            @for (s of series(); track s.key) {
              @if (!s.reference) {
                <span class="dot" [style.left.%]="x(hover()!)" [style.bottom.%]="y(points()[hover()!].values[s.key] ?? 0)" [style.background]="s.color"></span>
              }
            }
            <div class="tooltip" [class.left]="hover()! > points().length / 2" [style.left.%]="x(hover()!)" role="status">
              <strong>{{ points()[hover()!].title ?? points()[hover()!].label }}</strong>
              @for (s of series(); track s.key) {
                <span><i class="swatch" [style.background]="s.color"></i>{{ s.label }} : {{ format()(points()[hover()!].values[s.key] ?? 0) }}</span>
              }
            </div>
          }
          <!-- Zones de survol : une par point, plus larges que le tracé. -->
          <div class="hits">
            @for (point of points(); track $index; let i = $index) {
              <span tabindex="0" (mouseenter)="hover.set(i)" (focus)="hover.set(i)" (blur)="hover.set(null)" [attr.aria-label]="describe(point)"></span>
            }
          </div>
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
export class LineChartComponent {
  readonly series = input.required<ChartSeries[]>();
  readonly points = input.required<ChartPoint[]>();
  readonly caption = input('Période');
  readonly height = input(220);
  readonly format = input<(value: number) => string>(formatNumber);

  readonly hover = signal<number | null>(null);
  readonly max = computed(() => niceMax(Math.max(0, ...this.points().flatMap(point => this.series().map(s => point.values[s.key] ?? 0)))));
  readonly ticks = computed(() => [0, this.max() / 2, this.max()]);
  readonly labelEvery = computed(() => Math.max(1, Math.ceil(this.points().length / 12)));

  /** Position horizontale (en %) du centre du point i : chaque point occupe une colonne égale. */
  x(i: number): number {
    return (i + 0.5) / this.points().length * 100;
  }

  y(value: number): number {
    return value / this.max() * 100;
  }

  path(series: ChartSeries): string {
    return this.points().map((point, i) => `${this.x(i) * 10},${100 - this.y(point.values[series.key] ?? 0)}`).join(' ');
  }

  describe(point: ChartPoint): string {
    return `${point.title ?? point.label} : ` + this.series().map(s => `${s.label} ${this.format()(point.values[s.key] ?? 0)}`).join(', ');
  }
}

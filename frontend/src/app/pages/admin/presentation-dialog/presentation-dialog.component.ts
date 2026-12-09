import { Component, computed, inject, signal } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { Presentation, PresentationBlock } from '../../../config/activities';

export interface PresentationDialogData {
  activityName: string;
  slug: string;
  /** Page actuelle (personnalisée, ou par défaut) : point de départ de l'éditeur. */
  presentation: Presentation;
  /** La page a déjà été personnalisée (sinon c'est la page par défaut). */
  custom: boolean;
}

export type PresentationDialogResult = { action: 'save'; presentation: Presentation } | { action: 'reset' };

type Kind = PresentationBlock['kind'];
type Column = 'left' | 'right';

/** Bloc en cours d'édition : la liste est saisie une ligne par élément. */
interface DraftBlock { id: number; kind: Kind; text: string; items: string; style: 'pills' | 'bullets'; }

export const blockKinds: { kind: Kind; label: string; hint: string }[] = [
  { kind: 'p', label: 'Paragraphe', hint: 'Texte courant.' },
  { kind: 'h2', label: 'Intertitre', hint: 'Titre d’une partie.' },
  { kind: 'eyebrow', label: 'Surtitre', hint: 'Petit texte en capitales au-dessus d’un titre, ex. « La séance • 45 min ».' },
  { kind: 'lead', label: 'Introduction', hint: 'Phrase mise en avant, souvent avant une liste.' },
  { kind: 'list', label: 'Liste', hint: 'Un élément par ligne.' },
  { kind: 'quote', label: 'Citation', hint: 'Phrase encadrée qui conclut une partie.' },
  { kind: 'divider', label: 'Séparateur', hint: 'Petite vague entre deux parties.' }
];

/**
 * Éditeur de la page de présentation d'une activité : titre, accroche, puis deux colonnes
 * de blocs (paragraphes, intertitres, listes…) que le gestionnaire ajoute, modifie et réordonne.
 */
@Component({
  selector: 'app-presentation-dialog',
  standalone: true,
  imports: [MatDialogModule, MatButtonModule],
  templateUrl: './presentation-dialog.component.html',
  styleUrl: './presentation-dialog.component.css'
})
export class PresentationDialogComponent {
  readonly data = inject<PresentationDialogData>(MAT_DIALOG_DATA);
  private readonly dialogRef = inject<MatDialogRef<PresentationDialogComponent, PresentationDialogResult>>(MatDialogRef);

  readonly blockKinds = blockKinds;
  readonly columns: { key: Column; label: string }[] = [
    { key: 'left', label: 'Colonne de gauche' },
    { key: 'right', label: 'Colonne de droite' }
  ];
  private nextId = 1;

  readonly title = signal(this.data.presentation.title ?? '');
  readonly tagline = signal(this.data.presentation.tagline.join('\n'));
  readonly blocks = signal<Record<Column, DraftBlock[]>>({
    left: this.data.presentation.left.map(block => this.draft(block)),
    right: this.data.presentation.right.map(block => this.draft(block))
  });
  /** Colonne dont le menu « Ajouter un bloc » est ouvert. */
  readonly adding = signal<Column | null>(null);

  readonly defaultTitle = computed(() => {
    const name = this.data.activityName;
    return /^[aeiouyhàâäéèêëîïôöùûü]/i.test(name) ? `Découvrir l’${name}` : `Découvrir ${name}`;
  });
  readonly errors = computed(() => {
    const all = [...this.blocks().left, ...this.blocks().right];
    const messages: string[] = [];
    if (all.length === 0) messages.push('Ajoutez au moins un bloc.');
    if (all.some(block => block.kind !== 'divider' && block.kind !== 'list' && !block.text.trim())) messages.push('Un bloc de texte est vide.');
    if (all.some(block => block.kind === 'list' && !block.items.split('\n').some(item => item.trim()))) messages.push('Une liste est vide.');
    if (this.tagline().split('\n').filter(line => line.trim()).length > 4) messages.push('L’accroche compte au maximum 4 lignes.');
    return messages;
  });

  label(kind: Kind): string { return blockKinds.find(item => item.kind === kind)?.label ?? kind; }
  hint(kind: Kind): string { return blockKinds.find(item => item.kind === kind)?.hint ?? ''; }

  add(column: Column, kind: Kind): void {
    this.blocks.update(all => ({ ...all, [column]: [...all[column], { id: this.nextId++, kind, text: '', items: '', style: 'bullets' }] }));
    this.adding.set(null);
  }

  remove(column: Column, id: number): void {
    this.blocks.update(all => ({ ...all, [column]: all[column].filter(block => block.id !== id) }));
  }

  /** Monter (-1) ou descendre (+1) un bloc dans sa colonne. */
  move(column: Column, index: number, delta: -1 | 1): void {
    this.blocks.update(all => {
      const list = [...all[column]];
      const target = index + delta;
      if (target < 0 || target >= list.length) return all;
      [list[index], list[target]] = [list[target], list[index]];
      return { ...all, [column]: list };
    });
  }

  /** Passer un bloc dans l'autre colonne (à la fin). */
  switchColumn(column: Column, id: number): void {
    const other: Column = column === 'left' ? 'right' : 'left';
    this.blocks.update(all => {
      const block = all[column].find(item => item.id === id)!;
      return { ...all, [column]: all[column].filter(item => item.id !== id), [other]: [...all[other], block] };
    });
  }

  set(column: Column, id: number, patch: Partial<DraftBlock>): void {
    this.blocks.update(all => ({ ...all, [column]: all[column].map(block => block.id === id ? { ...block, ...patch } : block) }));
  }

  text(event: Event): string { return (event.target as HTMLInputElement | HTMLTextAreaElement).value; }

  save(): void {
    if (this.errors().length) return;
    const toBlock = (block: DraftBlock): PresentationBlock =>
      block.kind === 'divider' ? { kind: 'divider' }
        : block.kind === 'list' ? { kind: 'list', style: block.style, items: block.items.split('\n').map(item => item.trim()).filter(Boolean) }
          : { kind: block.kind, text: block.text.trim() };
    this.dialogRef.close({
      action: 'save',
      presentation: {
        title: this.title().trim() || undefined,
        tagline: this.tagline().split('\n').map(line => line.trim()).filter(Boolean),
        left: this.blocks().left.map(toBlock),
        right: this.blocks().right.map(toBlock)
      }
    });
  }

  reset(): void {
    if (confirm(`Revenir à la page par défaut de ${this.data.activityName} ? Vos modifications seront perdues.`)) {
      this.dialogRef.close({ action: 'reset' });
    }
  }

  private draft(block: PresentationBlock): DraftBlock {
    return {
      id: this.nextId++,
      kind: block.kind,
      text: block.text ?? '',
      items: (block.items ?? []).join('\n'),
      style: block.style ?? 'bullets'
    };
  }
}

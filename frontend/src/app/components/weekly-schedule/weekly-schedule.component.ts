import { Component, computed, input } from '@angular/core';
import { ActivityScheduleDto } from '../../models/activity.model';

const weekdays = ['Lundi', 'Mardi', 'Mercredi', 'Jeudi', 'Vendredi', 'Samedi', 'Dimanche'];

@Component({
  selector: 'app-weekly-schedule',
  templateUrl: './weekly-schedule.component.html',
  styleUrl: './weekly-schedule.component.css'
})
export class WeeklyScheduleComponent {
  readonly schedules = input.required<readonly ActivityScheduleDto[]>();
  readonly days = computed(() => weekdays.map((name, index) => ({
    name,
    // .NET DayOfWeek starts on Sunday (0).
    slots: this.schedules().filter(slot => slot.dayOfWeek === (index + 1) % 7)
      .sort((a, b) => a.localStartTime.localeCompare(b.localStartTime))
  })));
}

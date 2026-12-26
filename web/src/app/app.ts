import { Component, OnInit, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AdjusterStore } from './core/adjuster';
import { SystemInfoStore } from './core/system-info';

@Component({
  imports: [RouterOutlet, RouterLink, RouterLinkActive, MatToolbarModule, MatIconModule, MatButtonModule, MatTooltipModule],
  selector: 'app-root',
  styleUrl: './app.scss',
  templateUrl: './app.html',
})
export class App implements OnInit {
  protected readonly system = inject(SystemInfoStore);
  protected readonly adjuster = inject(AdjusterStore);

  ngOnInit(): void {
    this.system.load();
  }

  protected onAdjuster(event: Event): void {
    this.adjuster.set((event.target as HTMLInputElement).value);
  }
}

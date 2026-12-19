import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';

@Component({
  selector: 'app-crm-projects',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './crm-projects.component.html'
})
export class CrmProjectsComponent implements OnInit {
  tab: 'crm' | 'projects' = 'crm';
  leads: any[] = [];
  opportunities: any[] = [];
  projects: any[] = [];
  clients: any[] = [];
  tasks: any[] = [];
  timesheets: any[] = [];
  selectedProject: any = null;
  message = '';
  error = '';

  leadForm: any = { name: '', company: '', phone: '', email: '', source: '', status: 'new', notes: '' };
  oppForm: any = { leadId: '', title: '', amount: 0, stage: 'prospect', closeDate: '' };
  projectForm: any = { name: '', clientId: '', status: 'active', dueDate: '' };
  taskForm: any = { title: '', assignee: '', dueDate: '' };
  timesheetForm: any = { hours: 1, notes: '', date: new Date().toISOString().slice(0, 10) };

  constructor(private http: HttpClient) {}

  ngOnInit(): void {
    this.http.get<any>('/api/clients?page=1&pageSize=500').subscribe({ next: r => this.clients = r?.items ?? [], error: () => { this.error = 'Could not load clients.'; } });
    this.load();
  }

  load(): void {
    this.http.get<any[]>('/api/crm/leads').subscribe({ next: r => this.leads = r, error: () => this.error = 'Could not load leads.' });
    this.http.get<any[]>('/api/crm/opportunities').subscribe({ next: r => this.opportunities = r, error: () => { this.error = 'Could not load opportunities.'; } });
    this.http.get<any[]>('/api/projects').subscribe({ next: r => this.projects = r, error: () => { this.error = 'Could not load projects.'; } });
    this.http.get<any[]>('/api/projects/timesheets').subscribe({ next: r => this.timesheets = r, error: () => { this.error = 'Could not load timesheets.'; } });
  }

  clientName(id: string): string { return this.clients.find(c => c.id === id)?.name || '—'; }

  createLead(): void {
    if (!this.leadForm.name.trim()) { this.error = 'Lead name required.'; return; }
    this.http.post<any>('/api/crm/leads', { ...this.leadForm }).subscribe({
      next: () => { this.leadForm = { name: '', company: '', phone: '', email: '', source: '', status: 'new', notes: '' }; this.message = 'Lead created.'; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not create lead.'
    });
  }

  setLeadStatus(lead: any, status: string): void {
    this.http.put<any>(`/api/crm/leads/${lead.id}`, { ...lead, status }).subscribe({
      next: () => { this.message = `Lead moved to ${status}.`; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not update lead.'
    });
  }

  createOpp(): void {
    if (!this.oppForm.title.trim()) { this.error = 'Opportunity title required.'; return; }
    this.http.post<any>('/api/crm/opportunities', { ...this.oppForm, amount: Number(this.oppForm.amount || 0), closeDate: this.oppForm.closeDate || null }).subscribe({
      next: () => { this.oppForm = { leadId: '', title: '', amount: 0, stage: 'prospect', closeDate: '' }; this.message = 'Opportunity created.'; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not create opportunity.'
    });
  }

  setOppStage(opp: any, stage: string): void {
    this.http.put<any>(`/api/crm/opportunities/${opp.id}`, { ...opp, stage }).subscribe({
      next: () => { this.message = `Opportunity moved to ${stage}.`; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not update opportunity.'
    });
  }

  createProject(): void {
    if (!this.projectForm.name.trim()) { this.error = 'Project name required.'; return; }
    this.http.post<any>('/api/projects', { ...this.projectForm, clientId: this.projectForm.clientId || null, dueDate: this.projectForm.dueDate || null }).subscribe({
      next: () => { this.projectForm = { name: '', clientId: '', status: 'active', dueDate: '' }; this.message = 'Project created.'; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not create project.'
    });
  }

  openProject(p: any): void {
    this.selectedProject = p;
    this.http.get<any[]>(`/api/projects/${p.id}/tasks`).subscribe({ next: r => this.tasks = r, error: () => { this.error = 'Could not load tasks.'; } });
  }

  addTask(): void {
    if (!this.selectedProject || !this.taskForm.title.trim()) { this.error = 'Task title required.'; return; }
    this.http.post<any>(`/api/projects/${this.selectedProject.id}/tasks`, { ...this.taskForm, dueDate: this.taskForm.dueDate || null }).subscribe({
      next: () => { this.taskForm = { title: '', assignee: '', dueDate: '' }; this.message = 'Task added.'; this.openProject(this.selectedProject); },
      error: (e: any) => this.error = e?.error?.error || 'Could not add task.'
    });
  }

  nextTaskStatus(task: any): void {
    const status = task.status === 'todo' ? 'doing' : task.status === 'doing' ? 'done' : 'todo';
    this.http.post<any>(`/api/projects/${this.selectedProject.id}/tasks/${task.id}/status`, { status }).subscribe({
      next: () => this.openProject(this.selectedProject),
      error: (e: any) => this.error = e?.error?.error || 'Could not update task.'
    });
  }

  setProjectStatus(p: any, status: string): void {
    this.http.put<any>(`/api/projects/${p.id}`, { ...p, status }).subscribe({
      next: () => { this.message = `Project ${status}.`; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not update project.'
    });
  }

  addTimesheet(): void {
    if (!this.selectedProject) { this.error = 'Pick a project first.'; return; }
    if (!(Number(this.timesheetForm.hours) > 0)) { this.error = 'Hours must be > 0.'; return; }
    this.http.post<any>('/api/projects/timesheets', {
      projectId: this.selectedProject.id, hours: Number(this.timesheetForm.hours), notes: this.timesheetForm.notes, date: this.timesheetForm.date
    }).subscribe({
      next: () => { this.timesheetForm = { hours: 1, notes: '', date: new Date().toISOString().slice(0, 10) }; this.message = 'Timesheet saved.'; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not save timesheet.'
    });
  }

  removeTimesheet(t: any): void {
    if (!confirm('Delete this timesheet entry?')) return;
    this.http.delete(`/api/projects/timesheets/${t.id}`).subscribe({ next: () => this.load(), error: (e: any) => this.error = e?.error?.error || 'Could not delete timesheet.' });
  }
}

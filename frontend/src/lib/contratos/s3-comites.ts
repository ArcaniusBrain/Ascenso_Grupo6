export interface Evaluador {
  usuarioId: string;
  nombre: string;
}

export interface Directorio {
  autor: string;
  evaluadores: Evaluador[];
}

export interface Comite {
  id: string;
  programaId: string;
  autorId: string;
  autor: string;
  version: number;
  modificadoEnUtc: string;
  miembros: (Evaluador & { esJefatura: boolean })[];
}

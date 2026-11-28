/* =============================================
   TRAMITE FACIL MX — Frontend + PostgreSQL 19
   Semantic search, chatbot, IMSS citas,
   Document quality analyzer, Gov Portals & PG Viewer
   ============================================= */

'use strict';

const API_BASE = window.location.protocol === 'file:' ? 'http://localhost:8080' : '';

const APP_STATE = {
  backendOnline: false,
  clinicas: [],
  usuarios: [],
  activeUser: null,
  tramitesUsuario: [],
  selectedFecha: '',
  selectedHora: '',
  currentDbOverview: null,
  activeDbTable: 'usuarios'
};

// =============================================
// HTML ESCAPE HELPER
// =============================================
function escapeHtml(str) {
  if (str === null || str === undefined) return '';
  return String(str)
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

async function apiGet(path) {
  const res = await fetch(API_BASE + path);
  const data = await res.json();
  if (!res.ok || data.ok === false) {
    throw new Error(data.error || ('HTTP ' + res.status));
  }
  return data;
}

async function apiPost(path, body) {
  const res = await fetch(API_BASE + path, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body)
  });
  const data = await res.json();
  if (!res.ok || data.ok === false) {
    throw new Error(data.error || ('HTTP ' + res.status));
  }
  return data;
}

// =============================================
// DATA — Tramites Catalog
// =============================================
const TRAMITES_DB = [
  {
    id: 'imss-cita-medica',
    emoji: '🩺',
    title: 'Agendar Cita Médica IMSS',
    desc: 'Reserva tu consulta en tu Clínica (UMF) asignada eligiendo turno, consultorio, día y hora disponible.',
    longDesc: 'Agenda tu cita médica familiar o preventiva en el Instituto Mexicano del Seguro Social (IMSS). En esta misma página puedes consultar la disponibilidad en vivo de horarios y consultorios de tu UMF asignada.',
    category: 'salud',
    cost: 'Completamente gratuito para derechohabientes vigentes',
    time: 'Inmediato (2 minutos)',
    modality: ['online', 'presencial'],
    cost_type: 'free',
    tags: ['IMSS', 'cita', 'medica', 'medico', 'clinica', 'UMF', 'consultorio', 'turno', 'salud'],
    keywords: ['imss', 'cita', 'medica', 'doctor', 'clinica', 'umf', 'consultorio', 'turno', 'seguro'],
    portal: 'citamedicadigital.imss.gob.mx',
    portal_url: 'https://citamedicadigital.imss.gob.mx/',
    institution: 'Instituto Mexicano del Seguro Social (IMSS)',
    documents: [
      'CURP (18 caracteres)',
      'Número de Seguro Social (NSS - 11 dígitos)',
      'Correo electrónico personal',
      'Cartilla Nacional de Salud (para presentar el día de la cita)'
    ],
    steps: [
      'Ve a la sección "Agendar Cita Médica IMSS" en esta plataforma o entra a citamedicadigital.imss.gob.mx',
      'Verifica tu clínica UMF asignada, turno (Matutino/Vespertino) y consultorio',
      'Consulta los días hábiles y horarios disponibles en verde',
      'Confirma tu cita y guarda tu folio oficial de atención'
    ],
    relevance: 99,
    popular: true,
    scrollTarget: '#imss-citas'
  },
  {
    id: 'acta-nacimiento',
    emoji: '📄',
    title: 'Acta de Nacimiento',
    desc: 'Obtén o recupera tu acta de nacimiento desde cualquier lugar de México.',
    longDesc: 'El acta de nacimiento es el documento fundamental que acredita tu identidad como ciudadano mexicano. Puedes obtenerla en línea desde el RENAPO o en las oficinas del Registro Civil de tu estado.',
    category: 'identidad',
    cost: 'Gratuita (1a copia) · $50-100 copias adicionales',
    time: '15-30 minutos (en línea)',
    modality: ['online', 'presencial'],
    cost_type: 'free',
    tags: ['nacimiento', 'identidad', 'acta', 'registro civil', 'renapo', 'documento'],
    keywords: ['acta', 'nacimiento', 'registro', 'civil', 'documento', 'oficial'],
    portal: 'gob.mx/ActaNacimiento',
    portal_url: 'https://www.gob.mx/ActaNacimiento',
    institution: 'RENAPO / Registro Civil',
    documents: [
      'No se requieren documentos para la primera búsqueda',
      'CURP (opcional, agiliza la búsqueda)',
      'Nombre completo del registrado',
      'Fecha y lugar de nacimiento aproximados'
    ],
    steps: [
      'Entra al portal gob.mx/ActaNacimiento',
      'Busca tu registro con tu nombre completo y fecha de nacimiento',
      'Verifica que los datos sean correctos',
      'Descarga tu acta en formato PDF y valídala en nuestra sección de Documentos'
    ],
    relevance: 98,
    popular: true
  },
  {
    id: 'ine-renovacion',
    emoji: '🪪',
    title: 'Renovar INE / Credencial para Votar',
    desc: 'Renueva tu credencial del INE vencida o solicita una nueva por primera vez.',
    longDesc: 'La credencial para votar (INE) es el principal documento de identificación oficial en México. Debes renovarla si está vencida, dañada, o si cambiaste de domicilio. El trámite es completamente gratuito.',
    category: 'identidad',
    cost: 'Completamente gratuito',
    time: '1-3 días hábiles (entrega en 20 días)',
    modality: ['presencial'],
    cost_type: 'free',
    tags: ['INE', 'IFE', 'credencial', 'votar', 'identidad', 'renovar'],
    keywords: ['ine', 'credencial', 'votar', 'renovar', 'identificación', 'ife'],
    portal: 'citas.ine.mx',
    portal_url: 'https://citas.ine.mx/',
    institution: 'Instituto Nacional Electoral (INE)',
    documents: [
      'CURP actualizada',
      'Comprobante de domicilio reciente (máximo 3 meses)',
      'Acta de nacimiento original',
      'Credencial anterior (si la tienes)'
    ],
    steps: [
      'Agenda tu cita en citas.ine.mx o llama al 800 433 2000',
      'Localiza el módulo del INE más cercano a tu domicilio',
      'Acude puntualmente con todos tus documentos originales',
      'Recibe tu constancia y recoge tu credencial en ~20 días hábiles'
    ],
    relevance: 97,
    popular: true
  },
  {
    id: 'beca-benito-juarez',
    emoji: '🎓',
    title: 'Beca Bienestar - Benito Juárez',
    desc: 'Apoyo económico mensual para estudiantes de educación básica, media superior y superior.',
    longDesc: 'Las Becas Bienestar Benito Juárez son apoyos económicos mensuales del gobierno federal para estudiantes inscritos en escuelas públicas.',
    category: 'educacion',
    cost: 'Gratuito · Apoyo de $700 a $3,100 mensuales',
    time: '2-4 semanas para resolución',
    modality: ['online', 'presencial'],
    cost_type: 'free',
    tags: ['beca', 'educación', 'bienestar', 'benito juárez', 'estudiante', 'apoyo económico'],
    keywords: ['beca', 'estudiante', 'educación', 'apoyo', 'dinero', 'escuela', 'bienestar'],
    portal: 'becasbenitojuarez.gob.mx',
    portal_url: 'https://www.becasbenitojuarez.gob.mx/',
    institution: 'SEP / Bienestar',
    documents: [
      'CURP del estudiante',
      'Acta de nacimiento del estudiante',
      'Comprobante de inscripción escolar vigente',
      'Identificación oficial del tutor (INE)',
      'Comprobante de domicilio legible (PDF o JPG)'
    ],
    steps: [
      'Verifica si tu escuela está incluida en el programa oficial',
      'Prepara tus documentos escaneados y evalúa su legibilidad en nuestra plataforma',
      'Regístrate en becasbenitojuarez.gob.mx',
      'Espera la notificación de cita o entrega de tarjeta del Banco del Bienestar'
    ],
    relevance: 95,
    popular: true
  },
  {
    id: 'curp',
    emoji: '🔑',
    title: 'Consulta y Descarga de CURP',
    desc: 'Obtén tu Clave Única de Registro de Población de forma gratuita e inmediata.',
    longDesc: 'La CURP es el número de identidad único de cada mexicano y es necesaria para casi todos los trámites gubernamentales.',
    category: 'identidad',
    cost: 'Completamente gratuito',
    time: 'Inmediato (menos de 2 minutos)',
    modality: ['online'],
    cost_type: 'free',
    tags: ['CURP', 'identidad', 'clave', 'registro', 'población'],
    keywords: ['curp', 'clave', 'única', 'registro', 'población', 'número'],
    portal: 'gob.mx/curp',
    portal_url: 'https://www.gob.mx/curp/',
    institution: 'RENAPO',
    documents: ['Nombre completo', 'Fecha de nacimiento', 'Estado de nacimiento'],
    steps: [
      'Entra a gob.mx/curp',
      'Escribe tu nombre completo y datos de nacimiento',
      'Descarga la constancia en PDF oficial'
    ],
    relevance: 92,
    popular: true
  },
  {
    id: 'pasaporte',
    emoji: '✈️',
    title: 'Pasaporte Mexicano',
    desc: 'Tramita o renueva tu pasaporte mexicano para viajar al extranjero.',
    longDesc: 'El pasaporte mexicano es el documento oficial para viajar fuera del país. Debes tramitarlo con anticipación.',
    category: 'viaje',
    cost: '$735 (3 años) · $1,100 (6 años) · $1,500 (10 años)',
    time: '10-15 días hábiles',
    modality: ['presencial'],
    cost_type: 'paid',
    tags: ['pasaporte', 'viaje', 'extranjero', 'SRE'],
    keywords: ['pasaporte', 'viajar', 'extranjero', 'viaje', 'internacional'],
    portal: 'citas.sre.gob.mx',
    portal_url: 'https://citas.sre.gob.mx/',
    institution: 'Secretaría de Relaciones Exteriores (SRE)',
    documents: [
      'Acta de nacimiento certificada',
      'CURP impresa actualizada',
      'Identificación oficial vigente (INE)',
      'Comprobante de pago de derechos'
    ],
    steps: [
      'Agenda tu cita en citas.sre.gob.mx',
      'Paga los derechos en banco autorizado',
      'Acude puntualmente a la Delegación SRE con tus documentos originales'
    ],
    relevance: 88,
    popular: true
  },
  {
    id: 'rfc',
    emoji: '💰',
    title: 'Registro en el RFC (SAT)',
    desc: 'Obtén tu Registro Federal de Contribuyentes para trabajar legalmente o facturar.',
    longDesc: 'El RFC es necesario si eres trabajador, empresario o necesitas emitir facturas.',
    category: 'fiscal',
    cost: 'Gratuito',
    time: '30 min en línea + cita presencial',
    modality: ['online', 'presencial'],
    cost_type: 'free',
    tags: ['RFC', 'SAT', 'contribuyente', 'impuestos', 'factura'],
    keywords: ['rfc', 'sat', 'impuestos', 'contribuyente', 'facturar', 'trabajo'],
    portal: 'sat.gob.mx',
    portal_url: 'https://www.sat.gob.mx/',
    institution: 'SAT',
    documents: ['CURP', 'Acta de nacimiento', 'Comprobante de domicilio', 'INE'],
    steps: [
      'Entra a sat.gob.mx y realiza el pre-registro',
      'Agenda cita en el módulo del SAT más cercano',
      'Acude con tus documentos validados'
    ],
    relevance: 85,
    popular: false
  },
  {
    id: 'imss-afiliacion',
    emoji: '🏥',
    title: 'Afiliación al IMSS',
    desc: 'Accede a seguridad social y servicios médicos del IMSS como trabajador o familiar.',
    longDesc: 'El IMSS proporciona servicios médicos, pensiones y prestaciones sociales.',
    category: 'salud',
    cost: 'Gratuito para trabajadores registrados',
    time: 'Variable',
    modality: ['online', 'presencial'],
    cost_type: 'free',
    tags: ['IMSS', 'seguro', 'salud', 'afiliación'],
    keywords: ['imss', 'seguro', 'medico', 'salud', 'hospital', 'afiliacion'],
    portal: 'imss.gob.mx',
    portal_url: 'https://www.imss.gob.mx/tramites/afiliacion',
    institution: 'IMSS',
    documents: ['CURP', 'Acta de nacimiento', 'INE vigente', 'NSS', 'Comprobante de domicilio'],
    steps: [
      'Consulta tu NSS en imss.gob.mx',
      'Verifica tu clínica UMF asignada y registra a tus beneficiarios',
      'Agenda tu primera cita en nuestra sección IMSS'
    ],
    relevance: 82,
    popular: false
  }
];

// =============================================
// SEMANTIC SEARCH ENGINE
// =============================================
const SYNONYM_MAP = {
  'acta': ['acta', 'nacimiento', 'registro', 'civil'],
  'ine': ['ine', 'ife', 'credencial', 'votar', 'identificacion'],
  'beca': ['beca', 'apoyo', 'dinero', 'estudiante', 'educacion', 'escuela', 'bienestar'],
  'curp': ['curp', 'clave', 'unica', 'poblacion'],
  'pasaporte': ['pasaporte', 'viajar', 'viaje', 'extranjero', 'sre'],
  'rfc': ['rfc', 'sat', 'impuestos', 'factura', 'contribuyente'],
  'imss': ['imss', 'seguro', 'medico', 'salud', 'hospital', 'clinica', 'cita', 'consultorio', 'turno', 'umf']
};

function normalizeNoAccent(str) {
  return String(str || '').toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '');
}

function semanticSearch(query) {
  if (!query.trim()) return [];
  const q = normalizeNoAccent(query);
  const terms = q.split(/\s+/).filter(t => t.length > 2);

  const scored = TRAMITES_DB.map(tramite => {
    let score = 0;
    tramite.keywords.forEach(kw => {
      const kwNorm = normalizeNoAccent(kw);
      if (terms.some(t => kwNorm.includes(t) || t.includes(kwNorm))) score += 25;
    });
    tramite.tags.forEach(tag => {
      const tagNorm = normalizeNoAccent(tag);
      if (terms.some(t => tagNorm.includes(t) || t.includes(tagNorm))) score += 15;
    });
    const titleNorm = normalizeNoAccent(tramite.title);
    if (terms.some(t => titleNorm.includes(t))) score += 30;
    const descNorm = normalizeNoAccent(tramite.desc);
    if (terms.some(t => descNorm.includes(t))) score += 10;

    Object.entries(SYNONYM_MAP).forEach(([key, syns]) => {
      if (terms.some(t => syns.includes(t) || syns.some(s => s.includes(t)))) {
        if (tramite.id.includes(key) || tramite.tags.some(tag => normalizeNoAccent(tag).includes(key))) {
          score += 20;
        }
      }
    });
    return Object.assign({}, tramite, { searchScore: score });
  });

  return scored.filter(t => t.searchScore > 0).sort((a, b) => b.searchScore - a.searchScore).slice(0, 6);
}

function generateAISummary(query, results) {
  const q = normalizeNoAccent(query);
  if (q.includes('cita') || q.includes('imss') || q.includes('consultorio') || q.includes('clinica')) {
    return 'Puedes agendar tu <strong>Cita Médica del IMSS</strong> aquí mismo más abajo en la sección <strong>Agendar Cita Médica IMSS</strong>: selecciona tu clínica UMF asignada, turno (Matutino o Vespertino), consultorio y verifica los horarios disponibles por día y hora.';
  }
  if (q.includes('nacimiento') || q.includes('acta')) {
    return 'Encontré cómo obtener tu <strong>acta de nacimiento</strong>. Puedes descargarla en línea en <strong>gob.mx/ActaNacimiento</strong> y luego probar su legibilidad en formato PDF en nuestra sección de Documentos.';
  }
  if (q.includes('ine') || q.includes('credencial') || q.includes('renovar')) {
    return 'Para <strong>renovar tu INE</strong>, agenda cita en <strong>citas.ine.mx</strong> y verifica que tu comprobante de domicilio y acta de nacimiento sean nítidos y legibles antes de acudir.';
  }
  if (q.includes('beca') || q.includes('apoyo') || q.includes('estudi')) {
    return 'Encontré opciones de <strong>Becas Bienestar</strong>. Antes de subir tu constancia escolar o CURP al portal oficial, valídalas en nuestro analizador PDF/imagen.';
  }
  if (q.includes('curp')) {
    return 'Tu <strong>CURP</strong> se descarga gratis en menos de 2 minutos desde <strong>gob.mx/curp</strong>.';
  }
  if (q.includes('pasaporte')) {
    return 'Para tramitar tu <strong>pasaporte</strong> agenda tu cita en <strong>citas.sre.gob.mx</strong> y reúne acta certificada, CURP, INE vigente y pago de derechos.';
  }
  return 'Encontré <strong>' + results.length + ' trámite(s)</strong> relacionados con tu búsqueda. Haz clic en cualquier tarjeta para ver pasos y documentos.';
}

// =============================================
// CHAT BOT ENGINE (All Follow-ups + IMSS + Docs)
// =============================================
const CHAT_RESPONSES = {
  greetings: ['hola', 'buenas', 'buenos', 'hey', 'saludos', 'que tal', 'menu', 'inicio'],
  // IMSS Appointments & Clinic
  imss_cita: ['cita medica', 'agendar cita', 'agendar imss', 'cita imss', 'consultorio', 'clinica asignada', 'turno matutino', 'turno vespertino', 'disponibilidad imss', 'horario imss'],
  // Document upload & quality
  doc_calidad: ['calidad', 'legible', 'borrosa', 'borroso', 'oscura', 'subir documento', 'subir pdf', 'validar documento', 'probar imagen', 'document ai'],
  // Portals & PostgreSQL
  postgres_portal: ['postgresql', 'base de datos', 'escritorio', 'portal oficial', 'portales', 'conectar portal'],
  // INE follow-ups
  ine_comprobante: ['comprobante', 'domicilio', 'recibo', 'luz', 'agua', 'telefono', 'que comprobante'],
  ine_sin_cita: ['sin cita', 'sin agendar', 'puedo ir sin', 'necesito cita', 'tengo que agendar'],
  ine_perdida: ['perdi', 'extravi', 'robo', 'robaron', 'perdida', 'extraviada', 'ya no tengo'],
  ine: ['ine', 'credencial', 'votar', 'renovar ine', 'tramitar ine', 'sacar ine', 'nueva credencial'],
  // Acta follow-ups
  acta_no_aparece: ['no aparece', 'no encuentro', 'no sale', 'no lo encuentro', 'no encontro'],
  acta_apostilla: ['apostilla', 'apostillar', 'usar en otro pais', 'para el extranjero'],
  acta: ['acta', 'nacimiento'],
  // Becas
  beca_posgrado: ['maestria', 'doctorado', 'posgrado', 'conahcyt', 'conacyt', 'investigacion'],
  beca_universidad: ['universidad', 'licenciatura', 'carrera universitaria'],
  beca_prepa: ['prepa', 'preparatoria', 'bachillerato', 'media superior', 'cch'],
  beca_primaria: ['primaria', 'secundaria', 'basica', 'nino', 'ninos', 'hijo escolar'],
  beca: ['beca', 'apoyo economico', 'estudiante', 'escuela', 'bienestar', 'benito juarez'],
  // Pasaporte
  pasaporte_menor: ['menor', 'nino', 'hijo', 'hija', 'infante', 'menor de edad'],
  pasaporte: ['pasaporte', 'viajar', 'extranjero'],
  curp: ['curp', 'clave unica'],
  rfc: ['rfc', 'sat', 'impuestos', 'factura'],
  imss: ['imss', 'seguro medico', 'clinica', 'seguro social', 'nss']
};

const BOT_REPLIES = {
  greeting: {
    text: '¡Hola! 👋 Soy tu asistente de TrámiteFácil MX.\n\nPuedo explicarte cualquier trámite, guiarte para **agendar tu cita médica del IMSS** (por clínica, turno y consultorio) o **revisar si tus PDF o fotos (JPG/PNG) se ven claros y legibles** usando el botón 📎 de abajo.',
    quickReplies: ['🩺 Agendar cita IMSS', '📎 Revisar calidad de documento', '🪪 Renovar INE', '📄 Acta de nacimiento', '🎓 Pedir una beca']
  },
  imss_cita: {
    text: 'Para **agendar tu cita médica en el IMSS** sigue estos pasos aquí mismo:\n\n🏥 1. Sube o selecciona tu perfil en la barra superior para ver tu **Clínica UMF asignada, Turno y Consultorio**.\n📅 2. En la sección **Agendar Cita Médica IMSS** elige fecha o haz clic en un día hábil.\n⏰ 3. Selecciona un horario disponible en verde (Matutino 08:00–13:30 o Vespertino 14:00–19:30).\n✅ 4. Confirma tu cita: quedará registrada en **PostgreSQL** con folio oficial.\n\nSi necesitas también verificarlo en el portal oficial, puedes abrir **citamedicadigital.imss.gob.mx**.',
    quickReplies: ['📎 Revisar mi Cartilla IMSS', '🏥 Ir a sección Citas IMSS', '🌐 Ver portales oficiales']
  },
  doc_calidad: {
    text: '¡Con gusto reviso tus documentos! 📄🔍\n\nPuedes **adjuntar aquí mismo con el botón 📎** (o en la sección **Documentos & Portales**) archivos en formato **PDF, JPG, PNG o WEBP**.\n\nAnalizaré automáticamente:\n• **Resolución en píxeles** (mín. 1000×700 px recomendado)\n• **Brillo e iluminación** (detecta fotos muy oscuras o con reflejo de flash)\n• **Nitidez y enfoque** (detecta texto borroso)\n• **Integridad PDF** (si tiene texto seleccionable o contraseña bloqueada)\n\nTodo queda guardado en tu expediente dentro de **PostgreSQL**.',
    quickReplies: ['🪪 Qué debe verse en mi INE', '📄 Cómo tomar buena foto al documento', '🩺 Agendar cita IMSS']
  },
  postgres_portal: {
    text: 'Tus datos de **usuarios, citas médicas IMSS, trámites, documentos evaluados y conexiones a portales** están alojados localmente en **PostgreSQL 19** dentro de la carpeta del Escritorio (`Desktop\\pgsql\\data`).\n\nAdemás, en la sección **Documentos & Portales** puedes probar la conexión con portales oficiales (`gob.mx`, `imss.gob.mx`, `citas.ine.mx`, `sat.gob.mx`, etc.) y generar tu paquete de expediente validado.',
    quickReplies: ['🐘 Ver sección PostgreSQL', '📎 Subir documento de prueba']
  },
  acta: {
    text: '¡Perfecto! Puedes obtener tu **acta de nacimiento** en **gob.mx/ActaNacimiento**.\n\n📋 Solo necesitas tu CURP o nombre completo, fecha y estado de nacimiento.\n\n💡 Cuando descargues el PDF, puedes subirlo con el botón 📎 para validar que no esté dañado ni cifrado.',
    quickReplies: ['¿Y si no aparece mi registro?', '¿Puedo apostillarla?', '📎 Validar mi PDF de acta']
  },
  acta_no_aparece: {
    text: 'Si tu registro **no aparece en línea**, acude al **Registro Civil** del municipio donde naciste con tu CURP y el nombre completo de tus padres para solicitar la digitalización y copia certificada.',
    quickReplies: ['🪪 Renovar INE', '🩺 Agendar cita IMSS']
  },
  acta_apostilla: {
    text: 'Para **apostillar** tu acta:\n1. Solicita acta **certificada reciente** en el Registro Civil.\n2. Llévala a la **Secretaría General de Gobierno** de tu estado.\n3. Paga derechos estatales (tarda de 1 a 5 días hábiles).',
    quickReplies: ['✈️ Pasaporte', '📄 Acta de nacimiento']
  },
  ine: {
    text: 'Te explico cómo tramitar tu **INE** paso a paso 🪪:\n\n✅ **Costo:** Gratuito\n📅 **Paso 1:** Agenda cita en **citas.ine.mx** o llama al **800 433 2000**.\n📋 **Paso 2:** Lleva al módulo: acta de nacimiento, comprobante de domicilio (máx. 3 meses), CURP y tu INE anterior (si la tienes).\n⏰ **Paso 3:** Recoge tu nueva credencial en ~20 días hábiles.',
    quickReplies: ['¿Qué comprobante de domicilio sirve?', '¿Puedo ir sin cita?', '¿Y si perdí mi INE?']
  },
  ine_comprobante: {
    text: 'Para el INE, estos **comprobantes de domicilio** sí son válidos (máx. 3 meses): 📄\n\n✅ Recibo de luz (CFE), agua, gas, internet/teléfono fijo o estado de cuenta bancario.\n⚠️ No aceptan recibos de celular prepago.\n\n💡 ¿Quieres probar si la foto de tu comprobante está legible? Súbela aquí con el botón 📎.',
    quickReplies: ['¿Puedo ir sin cita?', '¿Y si perdí mi INE?', '📎 Probar foto del comprobante']
  },
  ine_sin_cita: {
    text: 'En casi todos los módulos del INE **la cita es obligatoria**. Agenda gratis en **citas.ine.mx** o al **800 433 2000**.',
    quickReplies: ['¿Qué comprobante de domicilio sirve?', '¿Y si perdí mi INE?']
  },
  ine_perdida: {
    text: 'Si **perdiste o te robaron tu INE**, agenda cita en **citas.ine.mx** indicando **reposición por robo o extravío** y presenta acta de nacimiento, CURP y comprobante de domicilio reciente.',
    quickReplies: ['¿Qué comprobante de domicilio sirve?', '🩺 Agendar cita IMSS']
  },
  beca: {
    text: '¡Te ayudo a encontrar tu **beca**! 🎓 ¿En qué nivel escolar estás?',
    quickReplies: ['Primaria o Secundaria', 'Preparatoria o Bachillerato', 'Universidad / Licenciatura', 'Maestría o Doctorado']
  },
  beca_primaria: {
    text: 'Para **primaria y secundaria**: **Beca Bienestar Benito Juárez**. Regístrate en **becasbenitojuarez.gob.mx** con CURP, comprobante escolar e INE del tutor.',
    quickReplies: ['📎 Revisar constancia escolar', '🩺 Agendar cita IMSS']
  },
  beca_prepa: {
    text: 'Para **preparatoria/bachillerato**: **Beca Bienestar Benito Juárez** de educación media superior (hasta $1,900/mes) en **becasbenitojuarez.gob.mx**.',
    quickReplies: ['📎 Revisar constancia escolar', '🪪 Renovar INE']
  },
  beca_universidad: {
    text: 'Para **licenciatura**: revisa **Jóvenes Escribiendo el Futuro** en **becasbenitojuarez.gob.mx** si tu plantel público es prioritario, además de las becas internas de tu universidad.',
    quickReplies: ['📎 Revisar historial o constancia', 'Maestría o Doctorado']
  },
  beca_posgrado: {
    text: 'Para **maestría o doctorado**: becas **CONAHCYT** en **conahcyt.mx/becas_posgrados** (requiere programa en el PNP, promedio mínimo 8.0 y CVU).',
    quickReplies: ['📎 Validar documentos PDF', '🌐 Ver portales oficiales']
  },
  curp: {
    text: 'Descarga tu **CURP** gratis al instante en **gob.mx/curp** y si quieres verificar que el PDF descargado esté correcto, súbelo con 📎.',
    quickReplies: ['📎 Validar PDF CURP', '🪪 Renovar INE']
  },
  pasaporte: {
    text: 'Para tu **pasaporte** agenda en **citas.sre.gob.mx** ($735 por 3 años, $1,100 por 6 años, $1,500 por 10 años). Lleva acta certificada, CURP, INE vigente y pago bancario.',
    quickReplies: ['Sí, es para un menor de edad', '📎 Validar documentos']
  },
  pasaporte_menor: {
    text: 'Para **menor de edad**: además del acta certificada del menor, deben acudir **ambos padres o tutores** con identificación vigente (o carta notariada del ausente) y el menor presente en la cita.',
    quickReplies: ['✈️ Pasaporte', '📄 Acta de nacimiento']
  },
  rfc: {
    text: 'Tu **RFC** se pre-registra en **sat.gob.mx** y se concluye en módulos del SAT con CURP, acta de nacimiento, INE y comprobante de domicilio.',
    quickReplies: ['📎 Validar comprobante de domicilio', '🩺 Agendar cita IMSS']
  },
  imss: {
    text: 'Con tu **NSS** y **CURP** puedes consultar tu vigencia en el IMSS y agendar cita médica aquí mismo según tu **clínica asignada, turno y consultorio**.',
    quickReplies: ['🩺 Agendar cita IMSS', '📎 Validar Cartilla IMSS']
  },
  default: {
    text: 'No encontré una respuesta exacta para esa frase, pero puedes usar el **buscador de arriba**, ir a **Agendar Cita Médica IMSS**, o adjuntar tu documento con **📎** para revisar su calidad.',
    quickReplies: ['🩺 Agendar cita IMSS', '📎 Revisar calidad de documento', '🪪 Renovar INE', '📄 Acta de nacimiento']
  }
};

function normalizeQuery(raw) {
  return String(raw || '')
    .replace(/\p{Emoji}/gu, ' ')
    .toLowerCase()
    .normalize('NFD').replace(/[\u0300-\u036f]/g, '')
    .replace(/\s+/g, ' ')
    .trim();
}

function matches(q, keywords) {
  return keywords.some(k => q.includes(k));
}

function getBotResponse(input) {
  const q = normalizeQuery(input);

  if (matches(q, CHAT_RESPONSES.greetings)) return BOT_REPLIES.greeting;
  if (matches(q, CHAT_RESPONSES.imss_cita)) return BOT_REPLIES.imss_cita;
  if (matches(q, CHAT_RESPONSES.doc_calidad)) return BOT_REPLIES.doc_calidad;
  if (matches(q, CHAT_RESPONSES.postgres_portal)) return BOT_REPLIES.postgres_portal;

  if (matches(q, CHAT_RESPONSES.ine_comprobante)) return BOT_REPLIES.ine_comprobante;
  if (matches(q, CHAT_RESPONSES.ine_sin_cita)) return BOT_REPLIES.ine_sin_cita;
  if (matches(q, CHAT_RESPONSES.ine_perdida)) return BOT_REPLIES.ine_perdida;
  if (matches(q, CHAT_RESPONSES.ine)) return BOT_REPLIES.ine;

  if (matches(q, CHAT_RESPONSES.acta_no_aparece)) return BOT_REPLIES.acta_no_aparece;
  if (matches(q, CHAT_RESPONSES.acta_apostilla)) return BOT_REPLIES.acta_apostilla;
  if (matches(q, CHAT_RESPONSES.acta)) return BOT_REPLIES.acta;

  if (matches(q, CHAT_RESPONSES.beca_posgrado)) return BOT_REPLIES.beca_posgrado;
  if (matches(q, CHAT_RESPONSES.beca_universidad)) return BOT_REPLIES.beca_universidad;
  if (matches(q, CHAT_RESPONSES.beca_prepa)) return BOT_REPLIES.beca_prepa;
  if (matches(q, CHAT_RESPONSES.beca_primaria)) return BOT_REPLIES.beca_primaria;
  if (matches(q, CHAT_RESPONSES.beca)) return BOT_REPLIES.beca;

  if (matches(q, CHAT_RESPONSES.pasaporte_menor)) return BOT_REPLIES.pasaporte_menor;
  if (matches(q, CHAT_RESPONSES.pasaporte)) return BOT_REPLIES.pasaporte;

  if (matches(q, CHAT_RESPONSES.curp)) return BOT_REPLIES.curp;
  if (matches(q, CHAT_RESPONSES.rfc)) return BOT_REPLIES.rfc;
  if (matches(q, CHAT_RESPONSES.imss)) return BOT_REPLIES.imss;

  return BOT_REPLIES.default;
}

// =============================================
// AUTOCOMPLETE SUGGESTIONS
// =============================================
const SUGGESTIONS = [
  { icon: '🩺', text: 'Agendar cita médica IMSS por clínica y consultorio', sub: 'Gratuito · Disponibilidad en tiempo real' },
  { icon: '📄', text: 'Sacar mi acta de nacimiento', sub: 'Gratuita · En línea · 5 min' },
  { icon: '🪪', text: 'Renovar mi credencial del INE', sub: 'Gratuita · Presencial · Agenda cita' },
  { icon: '🎓', text: 'Solicitar beca educativa Bienestar', sub: 'Gratuita · En línea y presencial' },
  { icon: '🔑', text: 'Consultar mi CURP', sub: 'Gratuita · En línea · Inmediato' },
  { icon: '✈️', text: 'Tramitar pasaporte mexicano', sub: 'De pago · Presencial · 10-15 días' },
  { icon: '💰', text: 'Registrarme en el RFC con el SAT', sub: 'Gratuita · En línea + presencial' }
];

// =============================================
// DOM HELPERS
// =============================================
function qs(sel, ctx = document) { return ctx.querySelector(sel); }

function formatText(text) {
  return escapeHtml(text)
    .replace(/\*\*(.*?)\*\*/g, '<strong>$1</strong>')
    .replace(/\n/g, '<br/>');
}

// =============================================
// TRAMITE CARD & MODAL
// =============================================
function renderTramiteCard(tramite, showRelevance = false) {
  const modalityBadges = tramite.modality.map(m =>
    m === 'online'
      ? '<span class="badge badge-online">En línea</span>'
      : '<span class="badge badge-presencial">Presencial</span>'
  ).join('');

  const costBadge = tramite.cost_type === 'free'
    ? '<span class="badge badge-free">Gratuito</span>'
    : '<span class="badge badge-paid">De pago</span>';

  const relevanceFill = showRelevance
    ? '<div class="relevance-bar"><div class="relevance-fill" style="width:' + Math.min(100, (tramite.searchScore || tramite.relevance)) + '%"></div></div>'
    : '';

  return (
    '<article class="tramite-card reveal" data-id="' + escapeHtml(tramite.id) + '" tabindex="0" role="button">' +
      '<div class="card-header">' +
        '<span class="card-emoji">' + tramite.emoji + '</span>' +
        '<div class="card-badges">' + costBadge + modalityBadges + '</div>' +
      '</div>' +
      '<h3 class="card-title">' + escapeHtml(tramite.title) + '</h3>' +
      '<p class="card-desc">' + escapeHtml(tramite.desc) + '</p>' +
      '<div class="card-meta">' +
        '<span>⏱ ' + escapeHtml(tramite.time) + '</span>' +
        '<span>🏛 ' + escapeHtml(tramite.institution.split('/')[0].trim()) + '</span>' +
      '</div>' +
      '<div class="card-action">' +
        '<span class="card-cta">Ver guía completa →</span>' +
        relevanceFill +
      '</div>' +
    '</article>'
  );
}

function openTramiteModal(tramiteId) {
  const tramite = TRAMITES_DB.find(t => t.id === tramiteId);
  if (!tramite) return;

  const modalityBadges = tramite.modality.map(m =>
    m === 'online'
      ? '<span class="badge badge-online">En línea</span>'
      : '<span class="badge badge-presencial">Presencial</span>'
  ).join('');
  const costBadge = tramite.cost_type === 'free'
    ? '<span class="badge badge-free">Gratuito</span>'
    : '<span class="badge badge-paid">De pago</span>';

  const stepsHTML = tramite.steps.map((step, i) =>
    '<li><span class="step-num">' + (i + 1) + '</span>' + escapeHtml(step) + '</li>'
  ).join('');
  const docsHTML = tramite.documents.map(doc =>
    '<div class="doc-item">' + escapeHtml(doc) + '</div>'
  ).join('');

  const extraAction = tramite.scrollTarget
    ? '<button type="button" class="btn-primary" id="modal-scroll-imss-btn">Agendar aquí ahora ↓</button>'
    : '';

  qs('#modal-content').innerHTML =
    '<div class="modal-tramite-header">' +
      '<span class="modal-emoji">' + tramite.emoji + '</span>' +
      '<h2 class="modal-title">' + escapeHtml(tramite.title) + '</h2>' +
      '<p class="modal-desc">' + escapeHtml(tramite.longDesc) + '</p>' +
      '<div class="modal-badges">' + costBadge + modalityBadges +
        '<span class="badge" style="background:rgba(29,233,182,0.1);color:#1de9b6;border:1px solid rgba(29,233,182,0.2)">🏛 ' + escapeHtml(tramite.institution) + '</span>' +
      '</div>' +
    '</div>' +
    '<div class="modal-body">' +
      '<div class="modal-info-grid">' +
        '<div class="info-item"><span class="info-label">💰 Costo</span><span class="info-value">' + escapeHtml(tramite.cost) + '</span></div>' +
        '<div class="info-item"><span class="info-label">⏱ Tiempo estimado</span><span class="info-value">' + escapeHtml(tramite.time) + '</span></div>' +
        '<div class="info-item"><span class="info-label">🌐 Portal oficial</span><span class="info-value">' + escapeHtml(tramite.portal) + '</span></div>' +
        '<div class="info-item"><span class="info-label">📍 Modalidad</span><span class="info-value">' + tramite.modality.map(m => m === 'online' ? 'En línea' : 'Presencial').join(' + ') + '</span></div>' +
      '</div>' +
      '<div class="modal-section"><div class="modal-section-title">📋 Documentos</div><div class="docs-list">' + docsHTML + '</div></div>' +
      '<div class="modal-section"><div class="modal-section-title">🧭 Pasos</div><ul class="steps-list">' + stepsHTML + '</ul></div>' +
      '<div class="modal-cta">' +
        extraAction +
        '<a href="' + escapeHtml(tramite.portal_url) + '" target="_blank" rel="noopener" class="btn-primary">Ir al portal oficial ↗</a>' +
        '<button class="btn-secondary" id="modal-chat-btn">💬 Preguntar al asistente</button>' +
      '</div>' +
    '</div>';

  qs('#modal-overlay').classList.add('show');
  document.body.style.overflow = 'hidden';

  const scrollBtn = qs('#modal-scroll-imss-btn');
  if (scrollBtn) {
    scrollBtn.addEventListener('click', () => {
      closeModal();
      qs(tramite.scrollTarget).scrollIntoView({ behavior: 'smooth' });
    });
  }

  qs('#modal-chat-btn').addEventListener('click', () => {
    closeModal();
    qs('#chat').scrollIntoView({ behavior: 'smooth' });
    setTimeout(() => {
      const inp = qs('#chat-input');
      inp.value = 'Tengo dudas sobre: ' + tramite.title;
      inp.focus();
    }, 500);
  });
}

function closeModal() {
  qs('#modal-overlay').classList.remove('show');
  document.body.style.overflow = '';
}

function performSearch(query) {
  if (!query.trim()) return;
  const resultsSection = qs('#results-section');
  resultsSection.style.display = 'block';
  setTimeout(() => resultsSection.scrollIntoView({ behavior: 'smooth', block: 'start' }), 80);
  qs('#results-query-text').textContent = '"' + query + '"';

  const grid = qs('#results-grid');
  grid.innerHTML = '<div class="skeleton" style="height:180px;border-radius:20px;"></div>'.repeat(3);
  qs('#ai-summary-content').innerHTML = '<div class="skeleton" style="height:18px;width:85%;"></div>';

  setTimeout(() => {
    const results = semanticSearch(query);
    qs('#ai-summary-content').innerHTML = results.length > 0
      ? generateAISummary(query, results)
      : '😔 No encontré trámites exactos. Prueba con "cita imss", "acta de nacimiento", "INE", "beca" o "pasaporte".';

    if (results.length > 0) {
      grid.innerHTML = results.map(t => renderTramiteCard(t, true)).join('');
      observeReveal();
      bindCardClicks(grid);
    } else {
      grid.innerHTML = '<div style="grid-column:1/-1;text-align:center;padding:30px;color:rgba(240,244,255,0.45)">No se encontraron coincidencias exactas.</div>';
    }
  }, 450);
}

// =============================================
// CHAT UI
// =============================================
function appendMessage(type, content, quickReplies = []) {
  const container = qs('#chat-messages');
  const initials = type === 'bot' ? '🤖' : '👤';
  const qrHTML = quickReplies.length
    ? '<div class="quick-replies">' + quickReplies.map(qr => '<button class="quick-reply">' + escapeHtml(qr) + '</button>').join('') + '</div>'
    : '';

  const msgHTML =
    '<div class="msg ' + type + '">' +
      '<div class="msg-avatar">' + initials + '</div>' +
      '<div class="msg-bubble">' + formatText(content) + qrHTML + '</div>' +
    '</div>';

  container.insertAdjacentHTML('beforeend', msgHTML);
  container.scrollTop = container.scrollHeight;

  if (quickReplies.length) {
    const lastMsg = container.lastElementChild;
    lastMsg.querySelectorAll('.quick-reply').forEach(btn => {
      btn.addEventListener('click', (e) => {
        e.stopPropagation();
        lastMsg.querySelectorAll('.quick-reply').forEach(b => {
          b.disabled = true;
          b.style.opacity = '0.45';
          b.style.cursor = 'default';
        });
        const label = btn.textContent.trim();
        if (label.includes('Ir a sección Citas IMSS')) {
          qs('#imss-citas').scrollIntoView({ behavior: 'smooth' });
          return;
        }
        if (label.includes('Ver sección PostgreSQL')) {
          qs('#visor-postgresql').scrollIntoView({ behavior: 'smooth' });
          return;
        }
        if (label.includes('Ver portales oficiales')) {
          qs('#documentos-pg').scrollIntoView({ behavior: 'smooth' });
          return;
        }
        if (label.includes('Subir documento') || label.includes('Probar foto') || label.includes('Revisar calidad') || label.includes('Revisar constancia') || label.includes('Validar PDF') || label.includes('Validar documentos') || label.includes('Validar mi PDF') || label.includes('Validar comprobante') || label.includes('Revisar mi Cartilla')) {
          appendMessage('user', label);
          appendMessage('bot', 'Puedes hacer clic aquí en el botón **📎** junto a la caja de chat, o ir a la sección **Prueba de Documentos** para subir tu PDF, JPG o PNG. En cuanto lo subas lo evalúo al instante.', ['📎 Subir archivo ahora']);
          return;
        }
        if (label.includes('Subir archivo ahora')) {
          qs('#chat-file-input').click();
          return;
        }
        sendChatMessage(label);
      });
    });
  }
}

function showTyping() {
  const container = qs('#chat-messages');
  container.insertAdjacentHTML('beforeend',
    '<div class="msg bot" id="typing-indicator"><div class="msg-avatar">🤖</div><div class="msg-bubble"><div class="typing-indicator"><div class="typing-dot"></div><div class="typing-dot"></div><div class="typing-dot"></div></div></div></div>'
  );
  container.scrollTop = container.scrollHeight;
}

function hideTyping() {
  const el = qs('#typing-indicator');
  if (el) el.remove();
}

function sendChatMessage(text) {
  if (!text.trim()) return;
  appendMessage('user', text);
  qs('#chat-input').value = '';
  showTyping();
  setTimeout(() => {
    hideTyping();
    const res = getBotResponse(text);
    appendMessage('bot', res.text, res.quickReplies || []);
  }, 550);
}

// =============================================
// CATALOG & ANIMATIONS
// =============================================
function renderTramitesGrid(category = 'all') {
  const grid = qs('#tramites-grid');
  const filtered = category === 'all' ? TRAMITES_DB : TRAMITES_DB.filter(t => t.category === category);
  grid.innerHTML = filtered.map(t => renderTramiteCard(t)).join('');
  observeReveal();
  bindCardClicks(grid);
}

function bindCardClicks(container) {
  container.querySelectorAll('.tramite-card').forEach(card => {
    const id = card.dataset.id;
    card.addEventListener('click', () => openTramiteModal(id));
    card.addEventListener('keydown', e => {
      if (e.key === 'Enter' || e.key === ' ') openTramiteModal(id);
    });
  });
}

function observeReveal() {
  const observer = new IntersectionObserver((entries) => {
    entries.forEach(entry => {
      if (entry.isIntersecting) {
        entry.target.classList.add('visible');
        observer.unobserve(entry.target);
      }
    });
  }, { threshold: 0.08 });
  document.querySelectorAll('.reveal').forEach(el => observer.observe(el));
}

function setupAutocomplete() {
  const input = qs('#search-input');
  const suggestions = qs('#search-suggestions');
  input.addEventListener('input', () => {
    const query = input.value;
    if (!query.trim() || query.length < 2) {
      suggestions.classList.remove('show');
      return;
    }
    const q = normalizeNoAccent(query);
    const matched = SUGGESTIONS.filter(s =>
      normalizeNoAccent(s.text).includes(q) || normalizeNoAccent(s.sub).includes(q)
    ).slice(0, 5);
    if (!matched.length) {
      suggestions.classList.remove('show');
      return;
    }
    suggestions.innerHTML = matched.map(s =>
      '<div class="suggestion-item" data-query="' + escapeHtml(s.text) + '">' +
        '<span class="suggestion-icon">' + s.icon + '</span>' +
        '<div class="suggestion-text"><strong>' + escapeHtml(s.text) + '</strong><span>' + escapeHtml(s.sub) + '</span></div>' +
      '</div>'
    ).join('');
    suggestions.classList.add('show');
    suggestions.querySelectorAll('.suggestion-item').forEach(item => {
      item.addEventListener('click', () => {
        input.value = item.dataset.query;
        suggestions.classList.remove('show');
        performSearch(item.dataset.query);
      });
    });
  });
  document.addEventListener('click', (e) => {
    if (!e.target.closest('.search-container')) suggestions.classList.remove('show');
  });
}

// =============================================
// POSTGRESQL BACKEND INTEGRATION
// =============================================
async function initBackendData() {
  const statusEl = qs('#pg-header-status');
  try {
    const health = await apiGet('/api/health');
    APP_STATE.backendOnline = true;
    const pg = health.postgres || {};
    statusEl.innerHTML = '🟢 PostgreSQL 19 Conectado · BD: ' + escapeHtml(pg.database || 'tramites_mx');
    statusEl.style.color = '#00e676';
    statusEl.style.borderColor = 'rgba(0, 230, 118, 0.35)';

    await Promise.all([loadClinicas(), loadUsuarios(), loadPortales()]);
    await loadDbOverview();
  } catch (err) {
    APP_STATE.backendOnline = false;
    statusEl.innerHTML = '🔴 Servidor local desconectado (ejecuta INICIAR_PROYECTO.bat)';
    statusEl.style.color = '#ff8a80';
    statusEl.style.borderColor = 'rgba(255, 82, 82, 0.4)';
    qs('#db-table-viewer').innerHTML =
      '<div class="feedback-banner error">No hay conexión con <code>http://localhost:8080</code> ni PostgreSQL. Haz doble clic en <strong>INICIAR_PROYECTO.bat</strong> dentro de <code>Desktop\\TramiteFacilMX</code> para encender PostgreSQL 19 y el servidor web.</div>';
  }
}

async function loadClinicas() {
  const data = await apiGet('/api/clinicas');
  APP_STATE.clinicas = data.clinicas || [];

  const selectImss = qs('#imss-clinica-select');
  const selectReg = qs('#reg-clinica');
  const optionsHtml = APP_STATE.clinicas.map(c =>
    '<option value="' + c.id + '">' + escapeHtml(c.clave_umf + ' · ' + c.nombre + ' (' + c.delegacion_estado + ')') + '</option>'
  ).join('');

  selectImss.innerHTML = optionsHtml;
  selectReg.innerHTML = optionsHtml;
}

function populateConsultoriosForClinic(clinicaId, preferredConsultorio) {
  const c = APP_STATE.clinicas.find(x => Number(x.id) === Number(clinicaId));
  const total = c ? Number(c.consultorios_total || 12) : 12;
  const sel = qs('#imss-consultorio-select');
  let html = '';
  for (let i = 1; i <= total; i++) {
    const label = 'Consultorio ' + i;
    html += '<option value="' + label + '">' + label + '</option>';
  }
  sel.innerHTML = html;
  if (preferredConsultorio) sel.value = preferredConsultorio;
}

async function loadUsuarios(selectUserId) {
  const data = await apiGet('/api/usuarios');
  APP_STATE.usuarios = data.usuarios || [];

  const sel = qs('#active-user-select');
  sel.innerHTML = APP_STATE.usuarios.map(u =>
    '<option value="' + u.id + '">' + escapeHtml(u.nombre_completo + ' (' + u.clave_umf + ')') + '</option>'
  ).join('');

  if (selectUserId) {
    sel.value = String(selectUserId);
  }
  const chosenId = Number(sel.value) || (APP_STATE.usuarios[0] && APP_STATE.usuarios[0].id);
  await setActiveUser(chosenId);
}

async function setActiveUser(userId) {
  const user = APP_STATE.usuarios.find(u => Number(u.id) === Number(userId)) || APP_STATE.usuarios[0];
  APP_STATE.activeUser = user || null;

  if (!user) return;

  qs('#active-user-pills').innerHTML =
    '<span class="meta-pill">CURP: <strong>' + escapeHtml(user.curp) + '</strong></span>' +
    '<span class="meta-pill">NSS: <strong>' + escapeHtml(user.nss) + '</strong></span>' +
    '<span class="meta-pill">🏥 ' + escapeHtml(user.clave_umf + ' · ' + user.turno_asignado + ' · ' + user.consultorio_asignado) + '</span>';

  applyUserClinicAssignment();
  await Promise.all([loadImssCitas(), loadUserTramitesAndDocs()]);
}

function applyUserClinicAssignment() {
  const u = APP_STATE.activeUser;
  if (!u) return;
  qs('#imss-clinica-select').value = String(u.clinica_asignada_id || 1);
  qs('#imss-turno-select').value = u.turno_asignado || 'Matutino';
  populateConsultoriosForClinic(u.clinica_asignada_id || 1, u.consultorio_asignado || 'Consultorio 4');

  if (!qs('#imss-fecha-input').value) {
    const tomorrow = new Date(Date.now() + 86400000);
    if (tomorrow.getDay() === 0) tomorrow.setDate(tomorrow.getDate() + 1);
    qs('#imss-fecha-input').value = tomorrow.toISOString().slice(0, 10);
  }
  loadImssDisponibilidad();
}

async function loadImssDisponibilidad() {
  if (!APP_STATE.backendOnline) return;
  const clinicaId = qs('#imss-clinica-select').value || 1;
  const turno = qs('#imss-turno-select').value || 'Matutino';
  const consultorio = qs('#imss-consultorio-select').value || 'Consultorio 1';
  const especialidad = qs('#imss-especialidad-select').value || 'Medicina Familiar';
  let fecha = qs('#imss-fecha-input').value;
  if (!fecha) {
    const tomorrow = new Date(Date.now() + 86400000);
    fecha = tomorrow.toISOString().slice(0, 10);
    qs('#imss-fecha-input').value = fecha;
  }

  try {
    const params = new URLSearchParams({
      clinica_id: clinicaId,
      fecha: fecha,
      turno: turno,
      consultorio: consultorio,
      especialidad: especialidad
    });
    const data = await apiGet('/api/imss/disponibilidad?' + params.toString());

    const cl = data.clinica || {};
    qs('#imss-banner-clinic').textContent = (cl.clave_umf || '') + ' — ' + (cl.nombre || '');
    qs('#imss-banner-address').textContent = (cl.direccion || '') + ' · Tel: ' + (cl.telefono || '');
    qs('#imss-banner-tags').innerHTML =
      '<span class="assign-tag">🕒 Turno: ' + escapeHtml(data.turno) + '</span>' +
      '<span class="assign-tag">🚪 ' + escapeHtml(data.consultorio) + '</span>' +
      '<span class="assign-tag">🩺 ' + escapeHtml(data.especialidad) + '</span>';

    qs('#imss-doctor-name').textContent = data.medico_asignado || 'Por asignar';
    qs('#imss-avail-summary').textContent = data.libres + ' de ' + data.total_horarios + ' horarios libres';
    qs('#imss-selected-date-label').textContent = data.fecha;
    qs('#imss-selected-shift-label').textContent = data.turno + ' · ' + data.consultorio;

    // 7-day strip
    const dayStrip = qs('#imss-day-strip');
    dayStrip.innerHTML = (data.calendario_dias || []).map(d =>
      '<button type="button" class="day-card ' + (d.fecha === data.fecha ? 'active' : '') + '" data-fecha="' + escapeHtml(d.fecha) + '">' +
        '<span class="day-card-title">' + escapeHtml(d.etiqueta) + '</span>' +
        '<span class="day-card-count">' + d.disponibles + '/' + d.total + ' libres</span>' +
      '</button>'
    ).join('');
    dayStrip.querySelectorAll('.day-card').forEach(btn => {
      btn.addEventListener('click', () => {
        qs('#imss-fecha-input').value = btn.dataset.fecha;
        APP_STATE.selectedHora = '';
        loadImssDisponibilidad();
      });
    });

    // Hour slots
    const slotsGrid = qs('#imss-slots-grid');
    slotsGrid.innerHTML = (data.slots || []).map(s => {
      if (!s.disponible) {
        return '<button type="button" class="slot-btn busy" disabled>' + escapeHtml(s.hora) + '<span class="slot-sub">Ocupado (' + escapeHtml(s.folio_ocupado || '') + ')</span></button>';
      }
      const isSelected = APP_STATE.selectedHora === s.hora;
      return '<button type="button" class="slot-btn ' + (isSelected ? 'selected' : '') + '" data-hora="' + escapeHtml(s.hora) + '">' + escapeHtml(s.hora) + '<span class="slot-sub">Disponible</span></button>';
    }).join('');

    slotsGrid.querySelectorAll('.slot-btn:not(:disabled)').forEach(btn => {
      btn.addEventListener('click', () => {
        slotsGrid.querySelectorAll('.slot-btn').forEach(b => b.classList.remove('selected'));
        btn.classList.add('selected');
        APP_STATE.selectedHora = btn.dataset.hora;
        APP_STATE.selectedFecha = data.fecha;
        qs('#imss-chosen-slot-text').textContent = data.fecha + ' a las ' + btn.dataset.hora + ' hrs (' + data.consultorio + ', ' + data.turno + ')';
        qs('#imss-confirm-btn').disabled = false;
      });
    });

    if (!data.slots.some(s => s.disponible && s.hora === APP_STATE.selectedHora)) {
      APP_STATE.selectedHora = '';
      qs('#imss-chosen-slot-text').textContent = 'Ninguno (elige un horario verde arriba)';
      qs('#imss-confirm-btn').disabled = true;
    }
  } catch (err) {
    qs('#imss-slots-grid').innerHTML = '<div style="grid-column:1/-1;color:#ff8a80">' + escapeHtml(err.message) + '</div>';
  }
}

async function confirmImssCita() {
  if (!APP_STATE.activeUser || !APP_STATE.selectedHora) return;
  const feedback = qs('#imss-booking-feedback');
  feedback.style.display = 'none';

  try {
    const payload = {
      usuario_id: APP_STATE.activeUser.id,
      clinica_id: Number(qs('#imss-clinica-select').value),
      especialidad: qs('#imss-especialidad-select').value,
      turno: qs('#imss-turno-select').value,
      consultorio: qs('#imss-consultorio-select').value,
      fecha_cita: qs('#imss-fecha-input').value,
      hora_cita: APP_STATE.selectedHora,
      motivo: qs('#imss-motivo-input').value || 'Consulta médica general'
    };

    const res = await apiPost('/api/imss/citas', payload);
    const c = res.cita;
    feedback.className = 'feedback-banner success';
    feedback.style.display = 'block';
    feedback.innerHTML =
      '✅ <strong>Cita médica confirmada en PostgreSQL!</strong><br/>' +
      'Folio: <strong>' + escapeHtml(c.folio) + '</strong> · Fecha: <strong>' + escapeHtml(c.fecha_cita + ' ' + c.hora_cita) + '</strong> · ' +
      escapeHtml(c.turno + ' · ' + c.consultorio) + ' · Médico: <strong>' + escapeHtml(c.medico_nombre) + '</strong>';

    APP_STATE.selectedHora = '';
    await Promise.all([loadImssDisponibilidad(), loadImssCitas(), loadUserTramitesAndDocs(), loadDbOverview()]);
  } catch (err) {
    feedback.className = 'feedback-banner error';
    feedback.style.display = 'block';
    feedback.textContent = '⚠️ ' + err.message;
    await loadImssDisponibilidad();
  }
}

async function loadImssCitas() {
  if (!APP_STATE.backendOnline) return;
  const data = await apiGet('/api/imss/citas');
  const tbody = qs('#imss-citas-tbody');
  const citas = data.citas || [];
  if (!citas.length) {
    tbody.innerHTML = '<tr><td colspan="8" class="empty-cell">No hay citas registradas todavía.</td></tr>';
    return;
  }
  tbody.innerHTML = citas.map(c => {
    const pillClass = c.estatus === 'CONFIRMADA' ? 'status-ok' : 'status-bad';
    const cancelBtn = c.estatus === 'CONFIRMADA'
      ? '<button type="button" class="btn-danger-mini cancel-cita-btn" data-id="' + c.id + '">Cancelar</button>'
      : '<span style="opacity:0.5">---</span>';

    return (
      '<tr>' +
        '<td><strong>' + escapeHtml(c.folio) + '</strong></td>' +
        '<td>' + escapeHtml(c.nombre_completo) + '<br/><small style="opacity:0.7">NSS: ' + escapeHtml(c.nss) + '</small></td>' +
        '<td>' + escapeHtml(c.clave_umf + ' · ' + c.clinica_nombre) + '</td>' +
        '<td>' + escapeHtml(c.turno) + '<br/><small>' + escapeHtml(c.consultorio) + '</small></td>' +
        '<td>' + escapeHtml(c.medico_nombre) + '<br/><small>' + escapeHtml(c.especialidad) + '</small></td>' +
        '<td><strong>' + escapeHtml(c.fecha_cita) + '</strong><br/>' + escapeHtml(c.hora_cita) + ' hrs</td>' +
        '<td><span class="status-pill ' + pillClass + '">' + escapeHtml(c.estatus) + '</span></td>' +
        '<td>' + cancelBtn + '</td>' +
      '</tr>'
    );
  }).join('');

  tbody.querySelectorAll('.cancel-cita-btn').forEach(btn => {
    btn.addEventListener('click', async () => {
      await apiPost('/api/imss/citas/cancelar', { cita_id: Number(btn.dataset.id) });
      await Promise.all([loadImssDisponibilidad(), loadImssCitas(), loadDbOverview()]);
    });
  });
}

// =============================================
// USER PROCEDURES & DOCUMENT LAB
// =============================================
async function loadUserTramitesAndDocs() {
  if (!APP_STATE.backendOnline || !APP_STATE.activeUser) return;
  const uid = APP_STATE.activeUser.id;
  const [trData, docData] = await Promise.all([
    apiGet('/api/tramites-usuario?usuario_id=' + uid),
    apiGet('/api/documentos?usuario_id=' + uid)
  ]);

  const tramites = trData.tramites || [];
  APP_STATE.tramitesUsuario = tramites;

  // Populate trámite select in doc uploader
  const sel = qs('#doc-tramite-select');
  sel.innerHTML = '<option value="0">Expediente general (sin trámite específico)</option>' +
    tramites.map(t => '<option value="' + t.id + '">' + escapeHtml(t.folio_tramite + ' — ' + t.tramite_nombre) + '</option>').join('');

  const tList = qs('#user-tramites-list');
  tList.innerHTML = tramites.length
    ? tramites.map(t =>
        '<div class="mini-item-card">' +
          '<div class="mini-item-top"><span>' + escapeHtml(t.folio_tramite + ' · ' + t.tramite_nombre) + '</span>' +
          '<span class="status-pill ' + (t.progreso_pct >= 75 ? 'status-ok' : 'status-warn') + '">' + escapeHtml(t.estatus) + ' (' + t.progreso_pct + '%)</span></div>' +
          '<div class="mini-item-sub">Portal: ' + escapeHtml(t.portal_destino) + (t.notas ? ' · ' + escapeHtml(t.notas) : '') + '</div>' +
        '</div>'
      ).join('')
    : '<div class="mini-item-sub">Este usuario aún no tiene trámites registrados. Haz clic en "+ Nuevo trámite".</div>';

  const docs = docData.documentos || [];
  const dList = qs('#user-docs-list');
  dList.innerHTML = docs.length
    ? docs.map(d =>
        '<div class="mini-item-card">' +
          '<div class="mini-item-top"><span>' + escapeHtml(d.tipo_documento + ' (' + d.formato + ')') + '</span>' +
          '<span class="status-pill ' + (d.es_legible ? 'status-ok' : 'status-bad') + '">' + d.puntaje_calidad + '/100 ' + (d.es_legible ? 'Legible' : 'Revisar') + '</span></div>' +
          '<div class="mini-item-sub">' + escapeHtml(d.nombre_archivo) + ' · ' + Math.round((d.tamano_bytes || 0) / 1024) + ' KB</div>' +
        '</div>'
      ).join('')
    : '<div class="mini-item-sub">Sube un archivo PDF, JPG o PNG para evaluarlo y guardarlo en PostgreSQL.</div>';
}

function readFileAsBase64(file) {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(reader.result);
    reader.onerror = () => reject(new Error('No se pudo leer el archivo seleccionado'));
    reader.readAsDataURL(file);
  });
}

async function uploadAndAnalyzeDocument(file, fromChat = false) {
  if (!file) return;
  if (!APP_STATE.backendOnline) {
    alert('El servidor local y PostgreSQL deben estar ejecutándose (usa INICIAR_PROYECTO.bat).');
    return;
  }

  const tipoDoc = qs('#doc-tipo-select').value || 'Documento Oficial';
  const tramiteId = Number(qs('#doc-tramite-select').value || 0);

  if (fromChat) {
    appendMessage('user', '📎 Subí el archivo "' + file.name + '" (' + tipoDoc + ') para revisar calidad y legibilidad.');
    showTyping();
  }

  try {
    const base64 = await readFileAsBase64(file);
    const result = await apiPost('/api/documentos/analizar', {
      usuario_id: APP_STATE.activeUser ? APP_STATE.activeUser.id : 1,
      tramite_id: tramiteId,
      tipo_documento: tipoDoc,
      filename: file.name,
      content_base64: base64
    });

    const doc = result.documento;
    const m = result.metricas;
    const sugerencias = Array.isArray(doc.sugerencias) ? doc.sugerencias : [];

    // Update Document Lab card
    const box = qs('#doc-analysis-result');
    box.style.display = 'block';
    const scoreBadge = qs('#doc-score-badge');
    scoreBadge.textContent = doc.puntaje_calidad;
    scoreBadge.className = 'score-circle ' + (doc.puntaje_calidad >= 80 ? '' : (doc.puntaje_calidad >= 60 ? 'mid' : 'low'));

    const statusBadge = qs('#doc-status-badge');
    statusBadge.textContent = doc.es_legible ? '✅ ' + doc.estado_validacion : '⚠️ ' + doc.estado_validacion;
    statusBadge.style.color = doc.es_legible ? '#00e676' : '#ff8a80';

    qs('#doc-analyzed-filename').textContent = doc.nombre_archivo + ' · Guardado en PostgreSQL (ID #' + doc.id + ')';
    qs('#doc-open-uploaded-link').href = API_BASE + result.archivo_url;

    const dims = (m.ancho_px && m.alto_px) ? (m.ancho_px + '×' + m.alto_px + ' px') : 'Documento vectorial';
    qs('#doc-metrics-strip').innerHTML =
      '<span class="metric-chip">Formato: <strong>' + escapeHtml(m.formato) + '</strong></span>' +
      '<span class="metric-chip">Resolución: <strong>' + escapeHtml(dims) + '</strong></span>' +
      '<span class="metric-chip">Brillo: <strong>' + m.brillo + '/255</strong></span>' +
      '<span class="metric-chip">Nitidez: <strong>' + m.nitidez + '</strong></span>' +
      '<span class="metric-chip">Peso: <strong>' + Math.round((doc.tamano_bytes || 0) / 1024) + ' KB</strong></span>';

    qs('#doc-chatbot-advice').innerHTML = '<strong>🤖 Sugerencia del Asistente:</strong><br/>' + escapeHtml(doc.diagnostico_chatbot);
    qs('#doc-suggestions-list').innerHTML = sugerencias.map(s => '<li>' + escapeHtml(s) + '</li>').join('');

    // Always notify chatbot with full suggestions
    if (fromChat) hideTyping();
    const botSugText =
      '📄 **Diagnóstico de "' + file.name + '"** (' + m.formato + ' · ' + dims + ')\n\n' +
      '🎯 **Calidad:** ' + doc.puntaje_calidad + '/100 · **Estado:** ' + (doc.es_legible ? 'Legible ✅' : 'Requiere corregir ⚠️') + '\n\n' +
      doc.diagnostico_chatbot +
      (sugerencias.length ? '\n\n💡 **Recomendaciones:**\n• ' + sugerencias.join('\n• ') : '') +
      '\n\n💾 Guardado en PostgreSQL (`documentos_subidos` ID #' + doc.id + ').';

    appendMessage('bot', botSugText, ['📎 Probar otro documento', '🌐 Conectar con portal oficial']);

    await Promise.all([loadUserTramitesAndDocs(), loadDbOverview()]);
  } catch (err) {
    if (fromChat) {
      hideTyping();
      appendMessage('bot', '⚠️ No pude analizar el archivo: ' + err.message);
    } else {
      alert('Error al analizar documento: ' + err.message);
    }
  }
}

// =============================================
// GOVERNMENT PORTALS CONNECTOR
// =============================================
async function loadPortales() {
  const data = await apiGet('/api/portales');
  const grid = qs('#portals-grid');
  grid.innerHTML = (data.portales || []).map(p =>
    '<div class="portal-card">' +
      '<h4>🏛 ' + escapeHtml(p.nombre) + '</h4>' +
      '<div class="portal-url">' + escapeHtml(p.url) + '</div>' +
      '<div class="portal-req"><strong>Trámite:</strong> ' + escapeHtml(p.tramite_relacionado) + '<br/><strong>Requisitos:</strong> ' + escapeHtml(p.requisitos_resumen) + '</div>' +
      '<div class="portal-actions">' +
        '<button type="button" class="btn-mini connect-portal-btn" data-codigo="' + escapeHtml(p.codigo) + '">🔗 Verificar y preparar paquete</button>' +
        '<a href="' + escapeHtml(p.url) + '" target="_blank" rel="noopener" class="btn-mini" style="background:rgba(68,138,255,0.14);color:#82b1ff;border-color:rgba(68,138,255,0.3)">Abrir sitio ↗</a>' +
      '</div>' +
    '</div>'
  ).join('');

  grid.querySelectorAll('.connect-portal-btn').forEach(btn => {
    btn.addEventListener('click', async () => {
      const box = qs('#portal-result-box');
      box.style.display = 'block';
      box.innerHTML = '⏳ Verificando disponibilidad HTTP con el portal oficial y armando paquete desde PostgreSQL...';
      try {
        const activeTramiteId = (APP_STATE.tramitesUsuario[0] && APP_STATE.tramitesUsuario[0].id) || 0;
        const res = await apiPost('/api/portales/conectar', {
          usuario_id: APP_STATE.activeUser ? APP_STATE.activeUser.id : 1,
          tramite_id: activeTramiteId,
          portal_codigo: btn.dataset.codigo
        });
        const c = res.conexion;
        box.innerHTML =
          '<div><strong>🌐 Resultado de conexión con ' + escapeHtml(c.portal_nombre) + '</strong></div>' +
          '<div style="margin-top:6px;">Estado: <strong>' + escapeHtml(c.estado_conexion) + '</strong> · Código HTTP: <strong>' + c.estado_http + '</strong> · Latencia: <strong>' + c.latencia_ms + ' ms</strong></div>' +
          '<div style="margin-top:4px;opacity:0.85;">' + escapeHtml(res.nota || '') + '</div>' +
          '<pre class="portal-json-pre">' + escapeHtml(JSON.stringify(c.payload_resumen, null, 2)) + '</pre>' +
          '<div style="margin-top:10px;"><a href="' + escapeHtml(c.url_oficial) + '" target="_blank" rel="noopener" class="btn-primary">Continuar en portal oficial ↗</a></div>';
        await Promise.all([loadUserTramitesAndDocs(), loadDbOverview()]);
      } catch (err) {
        box.innerHTML = '<div style="color:#ff8a80">⚠️ Error al conectar: ' + escapeHtml(err.message) + '</div>';
      }
    });
  });
}

// =============================================
// LIVE POSTGRESQL VIEWER
// =============================================
async function loadDbOverview() {
  if (!APP_STATE.backendOnline) return;
  const data = await apiGet('/api/db/overview');
  APP_STATE.currentDbOverview = data;

  const meta = data.meta || {};
  qs('#db-meta-name').textContent = meta.database || 'tramites_mx';
  qs('#db-meta-datadir').textContent = meta.data_directory || 'C:\\Users\\Joalonss\\Desktop\\pgsql\\data';
  qs('#db-meta-uploads').textContent = data.uploads_dir || 'C:\\Users\\Joalonss\\Desktop\\TramiteFacilMX\\uploads';
  qs('#db-meta-size').textContent = meta.db_size || '---';

  renderDbTable(APP_STATE.activeDbTable);
}

function renderDbTable(tableName) {
  APP_STATE.activeDbTable = tableName;
  const viewer = qs('#db-table-viewer');
  const overview = APP_STATE.currentDbOverview;
  if (!overview || !overview.tablas) return;

  const rows = overview.tablas[tableName] || [];
  if (!rows.length) {
    viewer.innerHTML = '<p class="empty-cell">La tabla <code>' + escapeHtml(tableName) + '</code> no tiene registros todavía.</p>';
    return;
  }

  const cols = Object.keys(rows[0]);
  const thead = '<thead><tr>' + cols.map(c => '<th>' + escapeHtml(c) + '</th>').join('') + '</tr></thead>';
  const tbody = '<tbody>' + rows.map(r =>
    '<tr>' + cols.map(c => {
      const val = r[c];
      const text = (val === null || val === undefined) ? 'NULL' : (typeof val === 'object' ? JSON.stringify(val) : String(val));
      return '<td>' + escapeHtml(text) + '</td>';
    }).join('') + '</tr>'
  ).join('') + '</tbody>';

  viewer.innerHTML = '<table class="data-table">' + thead + tbody + '</table>';
}

// =============================================
// INIT
// =============================================
document.addEventListener('DOMContentLoaded', () => {
  renderTramitesGrid();
  observeReveal();
  setupAutocomplete();

  setTimeout(() => {
    appendMessage('bot', BOT_REPLIES.greeting.text, BOT_REPLIES.greeting.quickReplies);
  }, 350);

  // Search bindings
  qs('#search-btn').addEventListener('click', () => performSearch(qs('#search-input').value));
  qs('#search-input').addEventListener('keydown', (e) => {
    if (e.key === 'Enter') {
      qs('#search-suggestions').classList.remove('show');
      performSearch(qs('#search-input').value);
    }
  });
  document.querySelectorAll('.chip').forEach(chip => {
    chip.addEventListener('click', () => {
      qs('#search-input').value = chip.dataset.query;
      performSearch(chip.dataset.query);
    });
  });

  // Catalog filters
  document.querySelectorAll('.cat-filter').forEach(btn => {
    btn.addEventListener('click', () => {
      document.querySelectorAll('.cat-filter').forEach(b => b.classList.remove('active'));
      btn.classList.add('active');
      renderTramitesGrid(btn.dataset.cat);
    });
  });

  // Modals
  qs('#modal-close').addEventListener('click', closeModal);
  qs('#modal-overlay').addEventListener('click', (e) => {
    if (e.target === qs('#modal-overlay')) closeModal();
  });

  qs('#open-register-user-btn').addEventListener('click', () => {
    qs('#user-modal-overlay').classList.add('show');
  });
  qs('#user-modal-close').addEventListener('click', () => {
    qs('#user-modal-overlay').classList.remove('show');
  });

  qs('#register-user-form').addEventListener('submit', async (e) => {
    e.preventDefault();
    const fb = qs('#reg-user-feedback');
    fb.style.display = 'none';
    try {
      const res = await apiPost('/api/usuarios', {
        nombre_completo: qs('#reg-nombre').value,
        curp: qs('#reg-curp').value,
        nss: qs('#reg-nss').value,
        email: qs('#reg-email').value,
        telefono: qs('#reg-telefono').value,
        codigo_postal: qs('#reg-cp').value,
        estado: qs('#reg-estado').value,
        clinica_asignada_id: Number(qs('#reg-clinica').value),
        turno_asignado: qs('#reg-turno').value,
        consultorio_asignado: qs('#reg-consultorio').value
      });
      fb.className = 'feedback-banner success';
      fb.style.display = 'block';
      fb.textContent = '✅ Usuario registrado correctamente en PostgreSQL (ID #' + res.usuario.id + ')';
      await loadUsuarios(res.usuario.id);
      await loadDbOverview();
      setTimeout(() => qs('#user-modal-overlay').classList.remove('show'), 900);
    } catch (err) {
      fb.className = 'feedback-banner error';
      fb.style.display = 'block';
      fb.textContent = '⚠️ ' + err.message;
    }
  });

  // Active citizen switch
  qs('#active-user-select').addEventListener('change', (e) => {
    setActiveUser(Number(e.target.value));
  });

  // IMSS controls
  qs('#imss-use-assigned-btn').addEventListener('click', applyUserClinicAssignment);
  qs('#imss-clinica-select').addEventListener('change', (e) => {
    populateConsultoriosForClinic(e.target.value);
    loadImssDisponibilidad();
  });
  ['#imss-especialidad-select', '#imss-turno-select', '#imss-consultorio-select', '#imss-fecha-input'].forEach(sel => {
    qs(sel).addEventListener('change', () => {
      APP_STATE.selectedHora = '';
      loadImssDisponibilidad();
    });
  });
  qs('#imss-confirm-btn').addEventListener('click', confirmImssCita);
  qs('#refresh-citas-btn').addEventListener('click', loadImssCitas);

  // Document uploader (dropzone + button)
  const dropzone = qs('#doc-dropzone');
  const fileInput = qs('#doc-file-input');
  qs('#doc-pick-btn').addEventListener('click', (e) => {
    e.stopPropagation();
    fileInput.click();
  });
  dropzone.addEventListener('click', () => fileInput.click());
  dropzone.addEventListener('dragover', (e) => { e.preventDefault(); dropzone.classList.add('dragover'); });
  dropzone.addEventListener('dragleave', () => dropzone.classList.remove('dragover'));
  dropzone.addEventListener('drop', (e) => {
    e.preventDefault();
    dropzone.classList.remove('dragover');
    if (e.dataTransfer.files && e.dataTransfer.files[0]) {
      uploadAndAnalyzeDocument(e.dataTransfer.files[0], false);
    }
  });
  fileInput.addEventListener('change', () => {
    if (fileInput.files && fileInput.files[0]) {
      uploadAndAnalyzeDocument(fileInput.files[0], false);
      fileInput.value = '';
    }
  });

  // New tramite inline form
  qs('#open-new-tramite-btn').addEventListener('click', () => {
    const f = qs('#new-tramite-form');
    f.style.display = f.style.display === 'none' ? 'block' : 'none';
  });
  qs('#save-new-tramite-btn').addEventListener('click', async () => {
    if (!APP_STATE.activeUser) return;
    const parts = qs('#new-tramite-catalog').value.split('|');
    await apiPost('/api/tramites-usuario', {
      usuario_id: APP_STATE.activeUser.id,
      tramite_codigo: parts[0],
      tramite_nombre: parts[1],
      portal_destino: parts[2],
      notas: qs('#new-tramite-notas').value
    });
    qs('#new-tramite-notas').value = '';
    qs('#new-tramite-form').style.display = 'none';
    await Promise.all([loadUserTramitesAndDocs(), loadDbOverview()]);
  });

  // Chat send & attach
  qs('#chat-send-btn').addEventListener('click', () => sendChatMessage(qs('#chat-input').value));
  qs('#chat-input').addEventListener('keydown', (e) => {
    if (e.key === 'Enter') sendChatMessage(qs('#chat-input').value);
  });
  qs('#chat-attach-btn').addEventListener('click', () => qs('#chat-file-input').click());
  qs('#chat-file-input').addEventListener('change', () => {
    const f = qs('#chat-file-input').files[0];
    if (f) {
      uploadAndAnalyzeDocument(f, true);
      qs('#chat-file-input').value = '';
    }
  });

  // PostgreSQL viewer tabs & refresh
  document.querySelectorAll('.db-tab').forEach(tab => {
    tab.addEventListener('click', () => {
      document.querySelectorAll('.db-tab').forEach(t => t.classList.remove('active'));
      tab.classList.add('active');
      renderDbTable(tab.dataset.table);
    });
  });
  qs('#db-refresh-btn').addEventListener('click', loadDbOverview);

  initBackendData();
});

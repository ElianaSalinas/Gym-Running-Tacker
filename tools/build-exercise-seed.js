// Convierte data/exercises.json (hasaneyldrm/exercises-dataset, MIT) en la semilla compacta de la app.
// Uso: node build-seed.js <exercises.json> <salida.json>
const fs = require('fs');
const [, , input, output] = process.argv;
const data = JSON.parse(fs.readFileSync(input, 'utf8'));

const muscle = {
  'pectorals': 'chest', 'chest': 'chest', 'upper chest': 'chest', 'serratus anterior': 'chest',
  'delts': 'shoulders', 'deltoids': 'shoulders', 'shoulders': 'shoulders', 'rear deltoids': 'shoulders', 'rotator cuff': 'shoulders',
  'biceps': 'biceps', 'brachialis': 'biceps',
  'triceps': 'triceps',
  'forearms': 'forearms', 'wrist flexors': 'forearms', 'wrist extensors': 'forearms', 'wrists': 'forearms', 'grip muscles': 'forearms', 'hands': 'forearms',
  'lats': 'lats', 'latissimus dorsi': 'lats',
  'upper back': 'upper_back', 'rhomboids': 'upper_back', 'back': 'upper_back',
  'traps': 'traps', 'trapezius': 'traps', 'levator scapulae': 'traps',
  'sternocleidomastoid': 'neck',
  'abs': 'abs', 'abdominals': 'abs', 'lower abs': 'abs', 'core': 'abs',
  'obliques': 'obliques',
  'lower back': 'lower_back', 'spine': 'lower_back',
  'glutes': 'glutes',
  'hip flexors': 'hip_flexors',
  'quads': 'quads', 'quadriceps': 'quads',
  'hamstrings': 'hamstrings',
  'adductors': 'adductors', 'inner thighs': 'adductors', 'groin': 'adductors',
  'abductors': 'abductors',
  'calves': 'calves', 'soleus': 'calves', 'shins': 'calves', 'ankles': 'calves', 'ankle stabilizers': 'calves', 'feet': 'calves',
  'cardiovascular system': 'cardio',
};

const equipment = {
  'body weight': 'Peso corporal', 'dumbbell': 'Mancuerna', 'cable': 'Polea', 'barbell': 'Barra',
  'leverage machine': 'Máquina de palanca', 'band': 'Banda elástica', 'resistance band': 'Banda elástica',
  'smith machine': 'Máquina Smith', 'kettlebell': 'Pesa rusa', 'weighted': 'Con lastre', 'stability ball': 'Fitball',
  'ez barbell': 'Barra Z', 'assisted': 'Asistido', 'sled machine': 'Prensa / trineo', 'medicine ball': 'Balón medicinal',
  'rope': 'Cuerda', 'roller': 'Rodillo', 'bosu ball': 'Bosu', 'olympic barbell': 'Barra olímpica',
  'wheel roller': 'Rueda abdominal', 'upper body ergometer': 'Ergómetro de brazos', 'skierg machine': 'SkiErg',
  'hammer': 'Martillo', 'stationary bike': 'Bicicleta estática', 'tire': 'Neumático', 'trap bar': 'Barra hexagonal',
  'elliptical machine': 'Elíptica', 'stepmill machine': 'Escaladora',
};

const bodyPart = {
  'back': 'Espalda', 'cardio': 'Cardio', 'chest': 'Pecho', 'lower arms': 'Antebrazos', 'lower legs': 'Piernas (bajo)',
  'neck': 'Cuello', 'shoulders': 'Hombros', 'upper arms': 'Brazos', 'upper legs': 'Piernas', 'waist': 'Abdomen',
};

const unknown = new Set();
const map = (dict, value) => { const v = dict[value.toLowerCase()]; if (v === undefined) unknown.add(value); return v; };

const out = data.map(e => {
  const primary = [map(muscle, e.target)].filter(Boolean);
  const secondary = [...new Set([e.muscle_group, ...e.secondary_muscles].map(m => map(muscle, m)).filter(Boolean))]
    .filter(m => !primary.includes(m));
  const type = e.body_part === 'cardio' ? 1 : e.equipment === 'body weight' ? 2 : 0;
  return {
    s: e.id,
    n: e.name.charAt(0).toUpperCase() + e.name.slice(1),
    t: type,
    e: map(equipment, e.equipment) ?? e.equipment,
    b: map(bodyPart, e.body_part) ?? e.body_part,
    p: primary,
    x: secondary,
    i: e.instruction_steps.es,
  };
});

if (unknown.size) { console.error('Sin traducir:', [...unknown].join(', ')); process.exit(1); }
fs.writeFileSync(output, JSON.stringify(out));
console.log(`${out.length} ejercicios → ${output} (${(fs.statSync(output).size / 1024).toFixed(0)} KB)`);
console.log('sin músculo principal:', out.filter(o => o.p.length === 0).length);

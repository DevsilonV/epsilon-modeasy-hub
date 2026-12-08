
# Build a DeepSeek Model (From Scratch) (MEAP 04 - 2026)

### 1. Ideas Principales

* **Construcción práctica desde cero en cuatro etapas**: El libro guía en la implementación en PyTorch de una versión reducida (*mini-DeepSeek*) ejecutable en hardware de consumo. Su hoja de ruta se divide en cuatro etapas: base del caché Key-Value (KV), arquitectura central (MLA y MoE), técnicas avanzadas de entrenamiento (MTP, cuantización FP8 y paralelismo DualPipe) y post-entrenamiento mediante aprendizaje por refuerzo y destilación de conocimiento.
* **Punto de inflexión en la IA de código abierto**: DeepSeek demostró que un modelo abierto puede rivalizar con los mejores sistemas propietarios (como OpenAI) a una fracción del costo de entrenamiento. Su aporte distintivo no fue solo liberar los pesos, sino publicar informes técnicos excepcionalmente detallados sobre sus datos y *pipelines* de entrenamiento que permiten reproducir y extender sus métodos.
* **Razonamiento emergente y compresión práctica**: En el post-entrenamiento, DeepSeek-R1 mostró que el razonamiento paso a paso puede emerger mediante aprendizaje por refuerzo puro (GRPO) con recompensas verificables, mientras que la destilación de conocimiento permite transferir esa capacidad a modelos mucho más pequeños (de 1.5B a 70B parámetros) aptos para hardware cotidiano.

---

### 2. Razones de Estudio

* **Democratización y comprensión desde primeros principios**: El libro busca romper la barrera por la cual el conocimiento para construir modelos de lenguaje de frontera estaba confinado a unos pocos grandes laboratorios, enseñando la teoría junto con el código para que el lector pueda modificar y ampliar estas arquitecturas.
* **Cerrar la brecha entre modelos abiertos y cerrados**: Antes de DeepSeek, los modelos propietarios dominaban el campo mediante APIs de pago y los modelos abiertos solían ir una generación por detrás; estudiar DeepSeek permite comprender cómo alcanzó el mismo nivel en razonamiento matemático y programación
* **Viabilidad en dispositivos locales**: El modelo completo DeepSeek-R1 cuenta con 670 mil millones de parámetros y exige un clúster de al menos 8 GPUs NVIDIA H100 (con un costo de hardware superior a \$200,000), lo que motiva el estudio de la destilación para llevar capacidades de razonamiento a portátiles y teléfonos

---

### 3. Problemas Encontrados

* **Cuello de botella de cómputo y memoria en la inferencia (KV Cache)**: La generación autorregresiva ingenua recalcula toda la secuencia en cada paso con complejidad cuadrática `O(n^2)`. Aunque el caché KV reduce el costo por token a lineal `O(n)`, introduce una presión de memoria masiva que crece con la longitud de secuencia, capas y cabezas (alcanzando ~400 GB hipotéticos a 100,000 tokens)
* **Compromiso entre memoria y expresividad en atención**: Soluciones previas como *Multi-Query Attention* (MQA) y *Grouped-Query Attention* (GQA) reducen el caché KV compartiendo proyecciones, pero degradan la especialización. Además, el codificador posicional RoPE resulta incompatible con el truco de absorción matemática que hace eficiente a MLA.
* **Hibridación, redundancia y desbalanceo en MoE**: Las redes *feed-forward* densas activan todos sus parámetros en cada token. Por su parte, los MoE tradicionales sufren de hibridación de conocimiento (*Knowledge Hybridity*, pocos expertos obligados a ser generalistas) y redundancia (*Knowledge Redundancy*, expertos duplicando conocimiento básico), mientras que las pérdidas auxiliares clásicas para balancear la carga interfieren con el aprendizaje del lenguaje.

---

### 4. Soluciones y Arquitectura Propuesta

* **Multi-Head Latent Attention (MLA) con Decoupled RoPE**: Proyecta claves y valores a un espacio latente comprimido (\\(d_{\text{latent}} = 512\\) en DeepSeek-V3 frente a \\(16,384\\) en MHA estándar), reduciendo el caché KV casi 64 veces sin perder la diversidad de las 128 cabezas gracias a matrices de proyección ascendente independientes. Para integrarlo con RoPE, divide la atención en una ruta de contenido (MLA pura) y una ruta posicional (RoPE desacoplado) cuyas salidas se suman.
* **DeepSeek-MoE**: Combina segmentación fina de expertos (*Fine-Grained Expert Segmentation*, muchos expertos más pequeños), aislamiento de expertos compartidos (*Shared Expert Isolation*, expertos densos para conocimiento común) y balanceo de carga sin pérdida auxiliar (*Auxiliary-Loss-Free Load Balancing*), que ajusta un sesgo dinámico en los *logits* del enrutador sin alterar la pérdida principal.
* **Multi-Token Prediction (MTP)**: Emplea una cadena causal de módulos MTP que refinan secuencialmente el estado oculto para predecir varios tokens futuros y fortalecer la planificación.
* **Post-entrenamiento con GRPO y Destilación basada en SFT**: Reemplaza PPO por *Group Relative Policy Optimization* (GRPO), eliminando el modelo de valor al normalizar recompensas sobre grupos de respuestas verificadas. A partir de DeepSeek-V3 se construye DeepSeek-R1 mediante ajuste fino inicial (*cold-start SFT*), RL puro, muestreo por rechazo (*rejection sampling*) y RL final. Finalmente, en lugar de destilación clásica con *soft targets*, entrena modelos estudiantes (Qwen2.5 y Llama-3) mediante SFT sobre ~800K trazas de razonamiento filtradas del maestro.

---

### 5. Finalización y Conclusiones

* **Validación empírica de la arquitectura**: En los experimentos comparativos del libro, MLA obtuvo la mejor perplejidad de validación (10.06 frente a 10.72 en MHA) reduciendo el caché KV a una cuarta parte (12.00 MB frente a 48.00 MB), y DeepSeek-MoE superó al MoE estándar en pérdida de validación (1.9450 frente a 1.9850) con un 22% más de rendimiento (*throughput*).
* **Desempeño de DeepSeek-R1 y sus modelos destilados**: DeepSeek-R1 igualó o superó a OpenAI-o1-1217 en *benchmarks* clave (80% en AIME 2024 y 97% en MATH-500). La destilación logró comprimir estas capacidades hasta ~450 veces: el modelo destilado de 1.5B superó a GPT-4o en AIME 2024 (29% vs. 9%) y el de 32B superó a o1-mini (72% vs. 64%).
* **Destilación frente a RL directo y límites de escala**: Sobre una misma arquitectura de 32B, la destilación superó al RL directo en 25.6 puntos porcentuales en AIME 2024 (72% vs. 47.0%) y resultó unas 20 veces más económica en generación de datos que el entrenamiento RL del maestro. Con todo, el libro concluye que la destilación transfiere capacidades existentes pero no crea habilidades nuevas más allá del maestro, situando el punto óptimo en modelos de 7B–14B para razonamiento general y de 1.5B–7B para dominios específicos como matemáticas.

---

### 6. Opinión

Esta lectura ha sido muy pesada. Usé Gemini Notebook para ir haciendo resúmenes por apartados debido a que contenía tanta información que me costaba distinguir entre lo importante y el "relleno"

Al final he conseguido comprender el sentido del libro, pero me ha dejado una sensación muy incómoda ya que no creo que haya conseguido obtener ni la mitad de todo el conocimiento que puede aportar.
Creo que, si llegas a comprenderlo (y tienes más conocimiento que yo del tema antes de la lectura) puedes sacar mucho provecho y puede llegar a ser una buena "guía".

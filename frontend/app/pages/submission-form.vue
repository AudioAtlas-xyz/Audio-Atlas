<script setup lang="ts">
import { ref, reactive, computed } from 'vue'
import { useAsyncData, useApi } from '#imports'
import type { Country } from '~/types/country'
import type {Genre} from "~/types/genre";
import type { CreateSubmissionRequest } from "~/types/CreateSubmissionRequest"
import * as z from 'zod'
import Stepper from '../components/submission/Stepper.vue';
import SubmissionHeader from "~/components/submission/SubmissionHeader.vue";
import FormSubmittedCard from '~/components/submission/FormSubmittedCard.vue';
import type {Instrument} from "~/types/instrument";
const { api } = useApi();
const step = ref(1);

const { data: countriesData } = await useAsyncData<Country[]>('submission-countries', () => api('/countries/all'))
const { data: genresData } = await useAsyncData<Genre[]>('submission-genres', () => api('/genres'))
const { data: instrumentData } = await useAsyncData<Instrument[]>('submission-instruments', () => api('/instruments'))

const state = reactive({
  countries: []
})

/**
 * Client-side sanity check only — the server parser is authoritative and does
 * the real extraction.
 *
 * Deliberately three simple patterns rather than one combined regex. Matching
 * the query string with `(.*&)?v=` backtracks quadratically on a long input,
 * and there is no need to parse the query with a regex at all: scanning for the
 * v parameter separately is linear and easier to read.
 */
const YOUTUBE_HOST = /^(https?:\/\/)?((www|m|music)\.)?youtube\.com\//i
const YOUTUBE_SHORT = /^(https?:\/\/)?(www\.)?youtu\.be\/[A-Za-z0-9_-]{11}/i
const YOUTUBE_PATH_ID = /^(https?:\/\/)?((www|m|music)\.)?youtube\.com\/(shorts|embed|live)\/[A-Za-z0-9_-]{11}/i
const YOUTUBE_WATCH_ID = /[?&]v=[A-Za-z0-9_-]{11}(&|$)/

function looksLikeYouTubeVideo(value: string): boolean {
  const v = value.trim()
  if (!v) return true // optional field
  if (YOUTUBE_SHORT.test(v) || YOUTUBE_PATH_ID.test(v)) return true
  return YOUTUBE_HOST.test(v) && /\/watch\?/i.test(v) && YOUTUBE_WATCH_ID.test(v)
}

const step1Schema = z.object({
  NewGenreName: z.string().min(1,'Genre name is required'),
  Aliases: z.array(z.string()).optional(),
  CountryIds: z.array(z.string()).min(1, 'At least one country is required'),
})

const step2Schema = z.object({
  Description: z.string().min(100,'Description is required (min. 100 characters)'),
  InstrumentIds: z.array(z.string()).optional(),
  ExampleSongYoutubeId: z.string().optional().refine(
    val => looksLikeYouTubeVideo(val ?? ''),
    { message: 'Must be a link to a single YouTube video (e.g. https://www.youtube.com/watch?v=...)' }
  ),
  IsSensitive: z.boolean(),
  SensitiveDescription: z.string().optional(),
}).superRefine((data, ctx) => { //sensitiveDescription is required only when sensitive=true
  if (data.IsSensitive && !data.SensitiveDescription?.trim()){
    ctx.addIssue({
      code: "custom",
      path: ['sensitiveDescription'],
      message: 'Cultural sensitivity description is required',
    })
  }
})

const step3Schema = z.object({
  PredecessorGenreIds: z.array(z.string()).optional(),
  SubGenreIds: z.array(z.string()).optional(),
  SimilarGenreIds: z.array(z.string()).optional(),
  SourceLinks: z.array(z.string()).optional(),
})

const isSubmitting = ref(false)
const submitError = ref<string | null>(null)
type ValidStep = 1 | 2 | 3 | 4 | 5;

function nextStep() {
  window.scrollTo({ top: 0, behavior: 'smooth' })
  currentStep.value++
}

function prevStep() {
  window.scrollTo({ top: 0, behavior: 'smooth' })
  currentStep.value--
}

function goToStep(step: ValidStep){
  window.scrollTo({ top: 0, behavior: 'smooth' })
  currentStep.value = step;
}
async function submitForm() {
  isSubmitting.value = true
  submitError.value = null

  const payload: CreateSubmissionRequest = {
    NewGenreName: submissionData.NewGenreName,
    Aliases: submissionData.Aliases,
    CountryIds: submissionData.CountryIds,
    Description: submissionData.Description,
    ExampleSongYoutubeId: submissionData.ExampleSongYoutubeId,
    IsSensitive: submissionData.IsSensitive,
    SensitiveDescription: submissionData.SensitiveDescription,
    PredecessorGenreIds: submissionData.PredecessorGenreIds,
    SubGenreIds: submissionData.SubGenreIds,
    SimilarGenreIds: submissionData.SimilarGenreIds,
    SourceLinks: submissionData.SourceLinks,
    StartDate: submissionData.StartDate ? submissionData.StartDate : null,
    EndDate: submissionData.EndDate ? submissionData.EndDate : null,
    InstrumentIds: submissionData.InstrumentIds,
  }

  try {
    console.log('Submitting payload:', JSON.stringify(payload, null, 2))
    const response = await api('/submissions', {
      method: 'POST',
      body: payload,
    })
    // handle success – e.g., redirect or show success message
    console.log('Submission successful', response)
    // navigate to a thank you page or reset form
    goToStep(5)
  } catch (err: any) {
    console.error('Submission failed', err)
    console.error('Status:', err.status)
    console.error('Response body:', err.data)
    console.error('Validation errors:', err.data?.errors)
    submitError.value = (typeof err.data === 'string' ? err.data : err.data?.message) || 'Failed to submit. Please try again.'
  } finally {
    isSubmitting.value = false
  }
}

const genreNames = computed(() =>
  genresData.value?.map(g => ({ label: g.name, value: g.id })) ?? []
)


function submitNewGenre(){
  //først sikre sig at man starter på en ny submission
  //redirect til step 1
  window.location.reload()
}

const countryNames = computed(() =>
  countriesData.value?.map(c => ({ label: c.name, value: c.id })) ?? []
)

const instrumentNames = computed(() =>
  instrumentData.value?.map(i => ({ label: i.type, value: i.id })) ?? []
)

// we need to be able to map from id to name otherwise on the last page the ids will be displayed instead of the names
// so the user won't know what instruments they inserted unless they go back.
const countryNameMap = computed(() => {
  const map: Record<string, string> = {}
  countriesData.value?.forEach(c => { map[c.id] = c.name })
  return map
})

const genreNameMap = computed(() => {
  const map: Record<string, string> = {}
  genresData.value?.forEach(g => { map[g.id] = g.name })
  return map
})

const instrumentNameMap = computed(() => {
  const map: Record<string, string> = {}
  instrumentData.value?.forEach(i => { map[i.id] = i.type })
  return map
})


//refs (reactive)
const currentStep = ref(1)

//All of the fields have been renamed to match the backend's "CreateSubmissionRequestDTO"
const submissionData = reactive ({
  // Step 1 fields:
  NewGenreName: '',
  Aliases: [] as string[],
  CountryIds: [] as string[], //origin
  //Step 2 fields:
  Description: '',
  InstrumentIds: [] as string[], //doesnt exist in backend DTO
  ExampleSongYoutubeId: '',
  IsSensitive: false,
  SensitiveDescription: '', //doesnt exist in backend DTO
  //step 3 fields:
  PredecessorGenreIds: [], //evolved from
  SubGenreIds: [], //gave rise to
  SimilarGenreIds: [], //similar genres
  SourceLinks: [] as string[], //should be a list at some point
  // 'step 4' fields:
  StartDate: '',
  EndDate: '',
})

</script>

<template>

  <div v-if="currentStep === 1">
    <SubmissionHeader/>
  <Stepper :current-state="currentStep" />
    <div :class="$style.genreidentityformcard">
      <UContainer style="padding: 3rem;">
      <div :class="$style.identity">Identity</div>
      <h1>Name this genre and tell us where it comes from.</h1>
      <UForm
        :state="submissionData"
        :schema="step1Schema"
        @submit="nextStep"
      >
        <div :class="$style.formFields">
          <UFormField label="GENRE NAME"  name="NewGenreName" required>
            <UInput v-model="submissionData.NewGenreName" placeholder="e.g Afrobeats" class="w-full"/>
            <h1> Name of the genre. </h1>
          </UFormField>

          <UFormField label="ALIASES" name="Aliases" hint="(Optional)">
            <UInputTags v-model="submissionData.Aliases" placeholder="Add an alias and press enter" class="w-full"/>
            <h1> Alternative names, transliterations or regional names. </h1>
          </UFormField>


          <UFormField label="COUNTRY / COUNTRIES OF ORIGIN" field="name" name="CountryIds" required>
            <SubmissionSelectMenu
              v-model="submissionData.CountryIds"
              :itemList="countryNames"
              class="w-full"/>
            <h1> Select all countries where this genre originated - not just where it became popular. </h1>
          </UFormField>
        </div>
        <div :class="$style.buttonAlone">
          <UButton type="submit" style="background-color: var(--color-aurora)">
            Next: About
            <UIcon name="i-heroicons-arrow-right-20-solid" />
          </UButton>
        </div>
      </UForm>


      </UContainer>
    </div>
  </div>

  <div v-if="currentStep === 2">
    <SubmissionHeader/>
    <Stepper :current-state="currentStep" />
    <div :class="$style.genreidentityformcard">
      <UContainer style="padding: 3rem;">
        <div :class="$style.identity">About</div>
        <h1>Describe the genre's sound, origins, and cultural significance. </h1>
        <UForm
          :state="submissionData"
          :schema="step2Schema"
          @submit="nextStep"
        >
          <div :class="$style.formFields">
            <UFormField label="DESCRIPTION" name="Description" required>
              <UTextarea v-model="submissionData.Description" placeholder="Describe the genre: it's sound, cultural context, history, and it's significance. " class="w-full" />
              <h1>Min. 100 characters.</h1>
            </UFormField>


            <UFormField label="INSTRUMENTS" name="InstrumentIds" hint="(Optional)">
              <SubmissionSelectMenu
                v-model="submissionData.InstrumentIds"
                :itemList ="instrumentNames"
                class="w-full"/>
              <h1>Traditional and modern instruments associated with this genre</h1>
            </UFormField>

            <UFormField label="EXAMPLE SONG" name="ExampleSongYoutubeId" hint="(Optional)">
              <UInput v-model="submissionData.ExampleSongYoutubeId" placeholder="e.g., https://www.youtube.com/watch?v=..." class="w-full" />
              <h1>Link to a representative link.</h1>
            </UFormField>

            <UFormField>
            <UCheckbox v-model="submissionData.IsSensitive" icon="ic:round-music-note" label="This genre may involve sacred or ceremonial traditions" name="IsSensitive" :ui="{base: 'rounded-full', indicator: 'rounded-full'}"/>
              <h1> Check this if the genre has cultural or religious significance that should be noted for respectful representation. </h1>
            </UFormField>

            <UFormField v-if="submissionData.IsSensitive" label="CULTURAL SENSITIVITY DESCRIPTION" name="sensitiveDescription" field="name" required>
              <UTextarea v-model="submissionData.SensitiveDescription" placeholder="What makes this genre culturally sensitive?" class="w-full"/>
              <h1> Describe how the genre may be culturally sensitive, sacred, or ceremonial. </h1>
            </UFormField>
          </div>
          <div :class="$style.buttonRow" style="color: var(--color-aurora)">
            <UButton @click="prevStep" style="background-color: var(--color-starlight)">
              <UIcon name="i-heroicons-arrow-left-20-solid" />
              Back
            </UButton>

            <UButton type="submit" style="background-color: var(--color-aurora)">
              Next: Connections
              <UIcon name="i-heroicons-arrow-right-20-solid" />
            </UButton>
          </div>
        </UForm>
      </UContainer>
    </div>
  </div>

  <div v-if="currentStep === 3">
    <SubmissionHeader/>
    <Stepper :current-state="currentStep" />
    <div :class="$style.genreidentityformcard">
      <UForm ref="form" :state="state" />
      <UContainer style="padding: 3rem;">
        <div :class="$style.identity">Connections</div>
        <h1>Link this genre to others and add your sources. All fields are optional. </h1>

        <UForm
        :state="submissionData"
        :schema="step3Schema"
        @sumbit="nextStep"
        >
          <div :class="$style.formFields">
            <UFormField label="EVOLVED FROM" field="name" name="PredecessorGenreIds">
              <!--- changed genrestate to submissionData --->
              <SubmissionSelectMenu
                v-model="submissionData.PredecessorGenreIds"
                :itemList="genreNames"
                class="w-full"/>
              <h1>Genres this one grew out of or was heavily influenced by.</h1>
            </UFormField>

            <UFormField label="GAVE RISE TO" field="name" name="SubGenreIds">
              <!--- changed genrestate to submissionData --->
              <SubmissionSelectMenu
                v-model="submissionData.SubGenreIds"
                :itemList ="genreNames"
                class="w-full"/>
              <h1>Genres that branched off or emerged from this one.</h1>
            </UFormField>

            <UFormField label="SIMILAR TO" field="name" name="SimilarGenreIds">
              <!--- changed genrestate to submissionData --->
              <SubmissionSelectMenu
                v-model="submissionData.SimilarGenreIds"
                :itemList ="genreNames"
                class="w-full"/>
              <h1>Genres with a similar sound, feel, or cultural context.</h1>
            </UFormField>

            <UFormField label="SOURCES" name="SourceLinks">
              <UInputTags v-model="submissionData.SourceLinks" placeholder="Add a link 'https://...' and press enter" style="color: var(--color-meta)" class="w-full"/>
              <h1>Wikipedia, academic papers, news articles, documentaries - anything that supports your submission. </h1>
            </UFormField>

          </div>

          <div :class="$style.buttonRow">
            <UButton @click="prevStep" style="background-color: var(--color-starlight)">
              <UIcon name="i-heroicons-arrow-left-20-solid" />
              Back
            </UButton>

            <UButton @click="nextStep" style="background-color: var(--color-aurora)">
              Next: Review
            </UButton>
          </div>
        </UForm>

      </UContainer>
    </div>
  </div>

  <div v-if="currentStep === 4">
    <div :class="$style.genreidentityformcard">
      <UForm ref="form" :state="state" />
      <UContainer style="padding: 3rem;">
        <div :class="$style.identity">Review & submit</div>
        <h1>Check everything looks right before submitting for curator review. </h1>

        <div :class = "$style.formFields">
          <div :class="$style.reviewStepWrapper">
            <div :class="$style.buttonRowheadline">
              <div :class="$style.reviewSubject">IDENTITY</div>
              <button type = "button" @click="goToStep(1)" :class="$style.editButton">
                Edit
              </button>
            </div>

            <div :class="$style.subjectName">Genre Name</div>
            <div :class = "$style.genreNames">{{submissionData.NewGenreName}}</div>

            <div :class="$style.subjectName">Aliases</div>
            <div :class="$style.wrapper">
              <template v-if="submissionData.Aliases.length">
                <span
                  v-for="(item, index) in submissionData.Aliases"
                  :key="index"
                  :class="$style.chip"
                >
                  {{ item }}
                </span>
              </template>
              <span v-else style="font-size: 11px; color: var(--color-meta); font-style: italic">None added</span>
            </div>

            <div :class="$style.subjectName">Countries of origin</div>
            <div :class="$style.wrapper">
              <span
                v-for="(item, index) in submissionData.CountryIds"
                :key="index"
                :class="$style.chip"
                >
                {{ countryNameMap[item] ?? item }}
                </span>
            </div>
          </div>

          <USeparator orientation="horizontal" class="my-8" />

          <div :class="$style.reviewStepWrapper">
              <div :class="$style.buttonRowheadline">
                <div :class="$style.reviewSubject">ABOUT</div>
                <button type = "button" @click="goToStep(2)" :class="$style.editButton">
                  Edit
                </button>
              </div>
            <div :class="$style.subjectName">Description</div>
            <div :class = "$style.textfield">{{submissionData.Description}}</div>
            <div :class="$style.subjectName">Instruments</div>
            <div :class="$style.wrapper">
              <template v-if="submissionData.InstrumentIds.length">
                <span
                  v-for="(item, index) in submissionData.InstrumentIds"
                  :key="index"
                  :class="$style.chip"
                >
                  {{ instrumentNameMap[item] ?? item }}
                </span>
              </template>
              <span v-else style="font-size: 11px; color: var(--color-meta); font-style: italic">None added</span>
            </div>

            <div :class="$style.subjectName">Playlist</div>
            <div :class="$style.textfield">
              <a
                v-if="submissionData.ExampleSongYoutubeId"
                :href="submissionData.ExampleSongYoutubeId"
                target="_blank"
                rel="noopener"
                style="color: var(--color-meta); text-decoration: underline; text-underline-offset: 2px; word-break: break-all"
              >{{ submissionData.ExampleSongYoutubeId }}</a>
              <span v-else style="font-size: 11px; color: var(--color-meta); font-style: italic">No example song provided</span>
            </div>
          </div>

          <USeparator orientation="horizontal" class="my-8" />

          <div :class="$style.reviewStepWrapper">
             <div :class="$style.buttonRowheadline">
              <div :class="$style.reviewSubject">CONNECTIONS</div>
              <button type = "button" @click="goToStep(3)" :class="$style.editButton">
                Edit
              </button>
            </div>
            <div :class="$style.subjectName">Evolved from</div>
            <div :class="$style.wrapper">
              <template v-if="submissionData.PredecessorGenreIds.length">
                <span
                  v-for="(item, index) in submissionData.PredecessorGenreIds"
                  :key="index"
                  :class="$style.chip"
                >
                  {{ genreNameMap[item] ?? item }}
                </span>
              </template>
              <span v-else style="font-size: 11px; color: var(--color-meta); font-style: italic">None added</span>
            </div>
            <div :class="$style.subjectName">Gave rise to</div>
            <div :class="$style.wrapper">
              <template v-if="submissionData.SubGenreIds.length">
                <span
                  v-for="(item, index) in submissionData.SubGenreIds"
                  :key="index"
                  :class="$style.chip"
                >
                  {{ genreNameMap[item] ?? item }}
                </span>
              </template>
              <span v-else style="font-size: 11px; color: var(--color-meta); font-style: italic">None added</span>
            </div>
            <div :class="$style.subjectName">Similar to</div>
            <div :class="$style.wrapper">
              <template v-if="submissionData.SimilarGenreIds.length">
                <span
                  v-for="(item, index) in submissionData.SimilarGenreIds"
                  :key="index"
                  :class="$style.chip"
                >
                  {{ genreNameMap[item] ?? item }}
                </span>
              </template>
              <span v-else style="font-size: 11px; color: var(--color-meta); font-style: italic">None added</span>
            </div>
            <div :class="$style.subjectName">Sources</div>
            <div :class="$style.wrapper">
              <template v-if="submissionData.SourceLinks.length">
                <span
                  v-for="(item, index) in submissionData.SourceLinks"
                  :key="index"
                  :class="$style.chip"
                >
                  {{ item }}
                </span>
              </template>
              <span v-else style="font-size: 11px; color: var(--color-meta); font-style: italic">None added</span>
            </div>

          </div>
        </div>

        <USeparator orientation="horizontal" class="my-8" />

        <div :class="$style.licensenotice">
          <div :class="$style.rectangle" />
          <div :class="$style.bySubmittingYour">By submitting, your contribution will be licensed under CC BY-NC-SA 4.0 and attributed to your Audio Atlas account. Submissions are reviewed by curators before appearing on the map.</div>
        </div>

         <USeparator orientation="horizontal" class="my-8" />

         <UAlert
            v-if="submitError"
            color="error"
            variant="soft"
            :description="submitError"
            class="mb-4"
          />

         <div :class="$style.buttonRow2" style="color: var(--color-aurora)">
            <UButton @click="prevStep" style="background-color: var(--color-starlight)">
              <UIcon name="i-heroicons-arrow-left-20-solid" />
              Back
            </UButton>

            <UButton type="submit" @click="submitForm" style="background-color: var(--color-aurora)">
              Submit for review
            </UButton>
          </div>

      </UContainer>
    </div>
  </div>

  <div v-if="currentStep === 5">
    <FormSubmittedCard
      :genre-name="submissionData.NewGenreName"
      @submit-another="submitNewGenre"
    />
  </div>
</template>

<style module>
.genreidentityformcard {
  width: min(90%, 640px);
  border-radius: 6px;
  background-color: var(--color-surface);
  border: 1px solid var(--color-border);
  box-sizing: border-box;
  text-align: left;
  font-size: 0.75rem;
  color: var(--color-meta);
  font-family: var(--font-sans);
  margin: 2rem auto 4rem auto;
}
.identity {
  width: auto;
  position: relative;
  font-size: 1.25rem;
  font-weight: 500;
  font-family: var(--font-sans);
  color: var(--color-ink);
  text-align: left;
  display: inline-block;
}

.reviewSubject {
  width: 57px;
  height: 13px;
  position: relative;
  font-size: 9px;
  letter-spacing: 0.2em;
  font-family: var(--font-mono);
  color: var(--color-meta);
  text-align: left;
  display: inline-block;
}

h1 {
  color: var(--color-meta);
}

.formFields {
  display: flex;
  flex-direction: column;
  gap: 1.5rem;
  margin-top: 1.5rem;
}


.buttonRow {
  display: flex;
  justify-content: space-between;
  align-items: center;
  margin-top: 7rem;
}

.buttonRow2 {
  display: flex;
  justify-content: space-between;
  align-items: center;
  margin-top: 2rem;
}

.buttonRowheadline {
  display: flex;
  justify-content: space-between;
  align-items: center;
}

.buttonAlone {
  display: flex;
  justify-content: right;
  align-items: center;
  margin-top: 7rem;
}


.editButton{
  width: 23px;
  height: 15px;
  position: relative;
  font-size: 12px;
  font-family: var(--font-sans);
  color: var(--color-aurora);
  text-align: left;
  display: inline-block;
}
.reviewStepWrapper {
  display: flex;
  flex-direction: column;
  gap: 8px;
  margin-bottom: 0px;
  width: 100%;
  align-items: stretch;
}

.reviewSubject {
  font-size: 12px;
  letter-spacing: 0.2em;
  font-family: var(--font-mono);
  color: var(--color-starlight);
  text-transform: uppercase;
}

.subjectName {
  width: auto;
  height: 14px;
  font-size: 13px;
  font-family: var(--font-sans);
  color: var(--color-white);
}

.textfield {
  width: 100%;
  height: auto;
  min-height: 20px;
  position: relative;
  font-size: 13px;
  line-height: 175%;
  font-weight: 300;
  font-family: var(--font-sans);
  color: var(--color-meta);
  text-align: left;
  display: block;
  word-wrap: break-word;
  background-color: var(--color-surface-2);
}



.genreNames{
  width: 100%;
  height: 20px;
  position: relative;
  font-size: 11px;
  line-height: 175%;
  font-weight: 300;
  font-family: var(--font-sans);
  color: var(--color-meta);
  text-align: left;
  display: inline-block;
  background-color: var(--color-surface-2);

}

.licensenotice {
width: 100%;
min-height: 44px;
height: auto;
position: relative;
border-radius: 3px;
background-color: var(--color-surface-2);
border: 1px solid var(--color-border);
box-sizing: border-box;
text-align: left;
font-size: 11px;
color: var(--color-meta);
font-family: var(--font-sans);
padding: 12px 16px 12px 20px;
}

.rectangle {
position: absolute;
top: 0px;
left: 0px;
background-color: var(--color-aurora);
width: 3px;
height: 100%;
border-radius: 3px 0 0 3px;
}
.bySubmittingYour {
display: block;
line-height: 178%;
font-weight: 300;
}

.chip {
width: fit-content;
padding: 0 12px;
height: 24px;
display: flex;
align-items: center;
justify-content: center;
position: relative;
border-radius: 12px;
background-color: color-mix(in srgb, var(--color-starlight) 12%, transparent);
border: 1px solid var(--color-starlight);
box-sizing: border-box;
overflow: hidden;
text-align: left;
font-size: 11px;
color: var(--color-starlight);
font-family: var(--font-sans);
}

.wrapper {
  display: flex;
  flex-wrap: wrap;
  flex-wrap: wrap;
  gap: 8px;
  margin-top: 4px;
}

UButton {
  cursor: pointer;
}

button {
  cursor: pointer;
}

</style>
